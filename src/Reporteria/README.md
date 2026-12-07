# Ascenso.Reporteria (Área 6)

Microservicio **Reportería y Cumplimiento: Reportería e Indicadores + Auditoría y Cumplimiento (RF-33 a RF-36 y RF-40, HU-67 a HU-72 y HU-80). Solo lee eventos de los demás servicios; nunca modifica sus datos.**
Sigue la plantilla del Área 2 (`src/Evaluacion`): hexagonal en cuatro proyectos, MediatR con behaviors, EF Core +
PostgreSQL, bitácora y outbox despachado por Hangfire con el sobre común de eventos.

| | |
|---|---|
| Puerto local | 5008 (`dotnet run`) |
| Base | `ascenso_reporteria` |
| Audiencia del JWT | `reporteria-api` |
| Salud | `GET /salud` |
| Eventos entrantes | `POST /internos/eventos`: guarda cada evento una sola vez en `eventos_recibidos` |

## HU-70 · Bitácora de auditoría

Cada servicio ya escribe su bitácora local en la misma transacción que la decisión (y la decisión no se confirma si
el registro falla, CA-70.4). Este servicio la **consolida** en `registro_de_bitacora`, una cadena sellada:

- **Sello encadenado:** cada registro guarda `secuencia`, `hash_anterior` y `hash = SHA-256(forma canónica + hash_anterior)`.
  El sello se calcula con un candado de la transacción (`pg_advisory_xact_lock`), así la secuencia no tiene huecos
  ni se repite aunque lleguen registros al mismo tiempo.
- **A lo sumo un registro por decisión:** índice único por el id del registro de origen.
- **Inmutable (CA-70.3, FA-2):** no hay edición ni borrado en la API; `PUT`, `PATCH` o `DELETE` sobre
  `api/reporteria/bitacora/...` responde 405 y queda `IntentoDeAlteracionDeBitacora` con quien lo intentó. En la base,
  un disparador rechaza `UPDATE`, `DELETE` y `TRUNCATE`. En producción el usuario del servicio debe tener solo
  `INSERT, SELECT` sobre la tabla (la tabla debe pertenecer a otro rol, el que corre las migraciones).
- **Datos sensibles (RD-25):** antes de guardar se quitan ingreso y composición familiar, contraseñas, secretos del
  segundo factor, códigos de un solo uso y tokens; las cuentas quedan con sus últimos 4 dígitos.
- **Verificación diaria (CA-70.5):** a las 03:00 de la Fundación (`Bitacora:CronDeVerificacion`) se recorre la cadena
  completa. Si un sello no coincide, se registra `IntegridadDeBitacoraComprometida` y se publica el evento del mismo
  nombre (`registroAfectadoId`, `secuencia`, `motivo`, `destinatarios: ["Direccion"]`) para que Comunicaciones alerte a
  la Dirección. Mientras la falla siga, cada verificación vuelve a avisar.
- Las decisiones de este mismo servicio (HU-67 en adelante) van directo a la cadena desde la unidad de trabajo.

### Contrato para los demás servicios: evento `RegistroDeBitacora`

Para que la bitácora de un servicio llegue a la consolidada, basta con publicar por su outbox, además del evento de
dominio, un mensaje de tipo `RegistroDeBitacora` con su fila de bitácora local, y agregar
`http://reporteria:8080/internos/eventos` a `EVENTOS_DESTINOS`. Ejemplo dentro de la unidad de trabajo de la
plantilla, junto al `_db.Bitacora.Add(...)` que ya existe:

```csharp
_db.Outbox.Add(new MensajeDeOutbox
{
    Id = Guid.NewGuid(),
    Tipo = "RegistroDeBitacora",
    Contenido = JsonSerializer.Serialize(new
    {
        eventoId = evento.EventoId, evento = tipo, agregado = entrada.Entity.GetType().Name,
        actorId = _usuario.Id.Valor, actorRol = _usuario.Rol, ocurridoEn = evento.OcurridoEn,
        datos = contenido // el JSON del evento
    }, SerializadorDeEventos.Opciones),
    OcurridoEn = evento.OcurridoEn,
    Correlacion = _correlacion.Id
});
```

Con esa forma mínima, la entidad sale de `{agregado}Id` (o `id`) en los datos; el programa de `programaId`; la persona
de `personaAfectadaId`, `postulanteId` o `becarioId`; los estados de `estadoAnterior` y `estadoNuevo`; y la
justificación de `justificacion`, `motivo` o `causa`. Quien quiera ser explícito puede mandar la forma completa:

```json
{
  "registroId": "uuid", "accion": "BecaRevocada", "ocurridoEn": "2026-12-06T15:00:00Z",
  "actor": { "tipo": "Usuario", "usuarioId": "uuid", "rol": "Coordinador", "nombre": null },
  "entidad": { "tipo": "Beca", "id": "uuid" },
  "programaId": "uuid", "personaAfectadaId": "uuid",
  "estadoAnterior": "Activa", "estadoNuevo": "Revocada", "justificacion": "Información falsa",
  "datos": { }
}
```

Para un proceso programado, `actor.tipo = "Sistema"` (o `actorRol = "Sistema"`) y el nombre del proceso en
`actor.nombre` o `proceso` (CA-70.2). Las acciones que exigen justificación están en
`Domain/Bitacora/CatalogoDeAcciones.cs`; validarla al decidir es de cada servicio. Si un registro llega sin ella, se
guarda igual (la decisión ya ocurrió) y queda una advertencia en el log.

## HU-71 · Consulta de la bitácora

| Ruta | Para qué |
| --- | --- |
| `GET api/reporteria/bitacora?entidadId=&personaId=&actorId=&accion=&programaId=&desde=&hasta=&pagina=&tamano=` | Búsqueda en orden cronológico (página de hasta 200). Sin coincidencias, `total = 0`, el aviso y los mismos filtros (FA-1). |
| `GET api/reporteria/bitacora/{id}` | Detalle de un registro con sus datos (ya enmascarados). |
| `GET api/reporteria/bitacora/exportar?formato=csv\|pdf&...` | El resultado en CSV (`;`, UTF-8) o PDF, hasta 10 000 registros. La exportación queda registrada como `BitacoraExportada` con sus filtros. |

- Exige sesión con verificación en dos pasos. Qué parte se ve lo decide el servicio de autorización del Área 7
  (HU-77, `AREA7_AUTORIZACION_URL` + `/internos/autorizacion/contexto/{id}`). Con el permiso `ConsultarBitacora`, la
  Dirección ve todo y un Coordinador solo sus programas, aunque pida otro (CA-71.4). Sin el permiso: 403 (CA-71.5).
  Si el Área 7 no responde: 503 y no se muestra nada.
- Las fechas `desde` y `hasta` son días de la Fundación (UTC-4) y ambos se incluyen.
- No hay edición ni borrado (CA-71.3, ver HU-70).
- En desarrollo, `Autorizacion__UsarSimulado=true` simula el Área 7 con los permisos base: la Dirección ve todo y los demás roles nada.
  Al Coordinador se le asignan programas en las pruebas. El servicio no arranca con esta clave fuera de Development.

## Estado

- Hecho: HU-70 bitácora de auditoría consolidada e inmutable y HU-71 consulta de la bitácora.
- Falta: HU-72 exportación para auditoría externa.
- Falta también: HU-67 consentimiento de presentación, HU-68 reporte de impacto, HU-69 reporte institucional y HU-80 panel de indicadores (proyecciones CQRS).
