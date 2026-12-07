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

## HU-72 · Exportación para auditoría externa

| Ruta | Para qué |
| --- | --- |
| `POST api/reporteria/auditoria/exportaciones/vista-previa` | Secciones y cantidades estimadas, sin generar nada (paso 2). Sin movimientos: `sinDatos` y el aviso. |
| `POST api/reporteria/auditoria/exportaciones` | Confirma: 202 y la exportación queda `Solicitada`; un trabajo de Hangfire la genera en el minuto siguiente. |
| `GET api/reporteria/auditoria/exportaciones[/{id}]` | Mis exportaciones y su estado (`Solicitada`, `Generada`, `SinDatos`, `Fallida`), faltantes y vencimiento. |
| `GET api/reporteria/auditoria/exportaciones/{id}/paquete` | El ZIP mientras el enlace esté vigente (7 días, `Exportacion__DiasDeVigencia`); vencido: 410. |
| `POST api/reporteria/auditoria/exportaciones/{id}/regeneracion` | Una exportación nueva con los mismos filtros (FA-4). |

- El cuerpo es `{ programaId?, periodo? | desde + hasta }`: programa vacío = todos; periodo (`2026-2`) o rango, no ambos.
  El periodo se traduce a fechas con el calendario del Área 7 (`AREA7_CALENDARIO_URL`).
- Contenido del ZIP: `LEEME.txt`, `resumen-financiero.csv` y `.pdf`, `desembolsos.csv`, `aportes.csv`,
  `documentos/<tipo>/…` y `faltantes.csv`. Los destinatarios van enmascarados y las cuentas solo con sus últimos 4
  dígitos; no hay datos socioeconómicos (CA-72.4).
- Los datos salen de proyecciones de eventos que ya publican los demás servicios (no se leen sus tablas):
  `OfertaAceptada` (beca → programa y carta), `DesembolsoPagado` y `DesembolsoDevuelto`, `AporteRegistrado` y
  `AporteAjustado`, `PresupuestoDelProgramaActualizado`, `UniversidadAliadaRegistrada` y `ConvenioRenovado`
  (convenios vigentes en el rango), `RankingEmitido` (acta) y `CasoLimiteResuelto`. Basta con incluir
  `http://reporteria:8080/internos/eventos` en `EVENTOS_DESTINOS`.
- **Documentos:** mientras las Áreas 2, 3 y 4 no acuerden cómo entregar sus archivos, cada documento queda en
  `faltantes.csv` y el paquete se genera igual (FA-2). En desarrollo, `DocumentosDeAuditoria__UsarSimulado=true` pone
  un texto por documento.
- El paquete se guarda en la base del servicio hasta un día después de vencer. Cuando el equipo habilite Firebase Storage
  para el Área 6, se cambia el adaptador `IAlmacenDePaquetes` por uno con URL firmada.
- Bitácora: `ExportacionParaAuditoriaSolicitada` (con el usuario) y `ExportacionParaAuditoriaGenerada` (con el
  solicitante y los filtros en los datos), CA-72.5. Comunicaciones avisa al solicitante al terminar (CA-72.2).
- Acceso: permiso `ExportarParaAuditoria` del Área 7 (Administrador financiero y Dirección) con verificación en dos pasos.
  Un Coordinador recibe 403, y una exportación ajena responde 404.

## HU-67 · Consentimiento de presentación al donante

| Ruta | Para qué |
| --- | --- |
| `GET api/reporteria/mis-becas/privacidad` | La privacidad de cada beca del becario conectado. |
| `GET api/reporteria/becas/{becaId}/consentimiento` | Donantes del programa, qué se puede compartir, qué nunca, estado (`SinDecision`, `Otorgado`, `Retirado`) e historial. |
| `POST api/reporteria/becas/{becaId}/consentimiento/otorgamiento` | `{ datos: ["Nombre","Universidad","Carrera","Promedio","Testimonio"], testimonio? }`. Cambiar los datos es otro otorgamiento. |
| `POST api/reporteria/becas/{becaId}/consentimiento/retiro` | Aplica a los reportes que se generen después; los enviados no cambian (CA-67.3). |

- Sin decisión no se comparte nada (CA-67.1). Ingreso familiar, composición familiar e identificación no se pueden
  autorizar: 400 con un mensaje claro (CA-67.4). El testimonio va con su texto (máximo 1000 caracteres).
- Solo el becario de la beca decide: se le reconoce por `BecarioHabilitado` (usuario ↔ becario) o por el claim
  `becarioId` del token. Cualquier otra persona recibe 403. Con la beca revocada o concluida no se puede otorgar (422).
- La beca y su estado vienen de `OfertaAceptada` y de `BecaActivada`, `BecaSuspendida`, `BecaReactivada`, `BecaRevocada`
  y `BecaConcluida`; los donantes del programa, de `AporteRegistrado` con el nombre de `DonanteRegistrado`.
- Cada otorgamiento y retiro queda en la bitácora con la beca como entidad, y Comunicaciones confirma al becario los
  datos que autorizó (CA-67.2). Los reportes de HU-68 usarán `AplicaA(fechaDeCorte, periodo)` del agregado.

## HU-68 · Reporte de impacto para un donante

| Ruta | Para qué |
| --- | --- |
| `POST api/reporteria/reportes-de-impacto` | `{ donanteId, periodo, programas? }`: genera el reporte (vista previa con la fecha de corte) y su PDF. Sin aportes ni becarios: 422 (FA-3). |
| `GET api/reporteria/reportes-de-impacto[?donanteId=]` y `/{id}` | Reportes generados. |
| `GET api/reporteria/reportes-de-impacto/{id}/pdf` | El PDF. |
| `POST api/reporteria/reportes-de-impacto/{id}/envio` | Toma el contacto del donante en Programas y le envía el enlace de descarga; sin correo válido queda `GeneradoSinEnvio` con el aviso (FA-4). |
| `GET api/reporteria/reportes-de-impacto/enlaces/{token}` | Anónima: el PDF para el donante mientras el enlace esté vigente (30 días, `ReporteDeImpacto__DiasDeVigenciaDelEnlace`); si no, 410. |
| `POST`, `GET`, `DELETE api/reporteria/reportes-de-impacto/programaciones` | Envío automático al cierre de cada periodo (FA-5). |

- Sección agregada por programa: becarios, distribución por universidad y carrera, aporte del donante, comprometido,
  desembolsado, promedio agregado y tasas de renovación, conclusión y revocación. Los grupos con menos becarios que el
  umbral (5, `ReporteDeImpacto__Umbral`) van en "Otras", y si "Otras" queda por debajo absorbe al grupo más pequeño;
  un promedio de menos becarios que el umbral no se muestra (CA-68.4).
- Perfiles individuales: solo los becarios cuyo consentimiento (HU-67) aplica a la fecha de corte y solo con lo que
  autorizaron (CA-68.3). Si no hay ninguno, el reporte lo indica (FA-2). Las proyecciones no tienen columnas de
  ingreso, familia ni identificación (CA-68.2).
- Datos, solo de eventos: `AporteRegistrado`/`AporteAjustado` (un aporte es del periodo si trae su `periodoAcademicoId`
  o se registró entre sus fechas), `OfertaEmitida` (universidad y carrera) + `OfertaAceptada`, nombres de
  `UniversidadAliadaRegistrada` y `CarreraDelConvenioAgregada`, `DesembolsoPagado`/`Devuelto`,
  `PresupuestoDelProgramaActualizado`, `BecaRenovada`, `BecaConcluida`, `BecaRevocada` y `DonanteRegistrado`.
- **Pendiente con otras áreas:** el Área 5 aún no publica el promedio; se acepta `RendimientoAcademicoRegistrado` (o
  `ReporteAcademicoRecibido`) con `{ becaId, promedio, periodo }`. El nombre del becario se toma de `nombre` en
  `BecarioHabilitado` si Programas lo agrega; mientras tanto el perfil dice "Nombre no disponible".
- Envío: el contacto del donante se consulta en `GET {AREA3_PROGRAMAS_URL}/api/programas/donantes/{id}` con la sesión
  de la Dirección; Comunicaciones manda el correo con el enlace (`REPORTERIA_URL_PUBLICA`). El proceso programado no tiene
  esa sesión, así que usa el contacto guardado al programar y se refresca cada vez que la Dirección envía un reporte.
- Programación: cuando llega `PeriodoActualCambiado` del Área 7, cada programación activa queda pendiente para el
  periodo que cerró y un trabajo de Hangfire (cada minuto) la genera y envía como el sistema. Hay que agregar
  `http://reporteria:8080/internos/eventos` en `EVENTOS_DESTINOS` de Administración.
- El PDF se guarda en la base del servicio hasta que haya Firebase Storage para el Área 6. Diseño con logotipo pendiente.
- Bitácora: `ReporteDeImpactoGenerado`, `ReporteDeImpactoEnviado` (usuario, donante, periodo y archivo, CA-68.5),
  `ReporteDeImpactoGeneradoSinEnvio`, `ReporteDeImpactoProgramado` y `ProgramacionDeReporteDeImpactoCancelada`.
- Acceso: permiso `GenerarReporteDeImpacto` del Área 7 (Dirección) con verificación en dos pasos; un Coordinador recibe 403.

## HU-69 · Consolidado institucional

| Ruta | Para qué |
| --- | --- |
| `GET api/reporteria/consolidado-institucional` | `?periodo=AAAA-N\|todos` (vacío = el periodo actual del calendario), `programaId`, `universidadId`, `carreraId` y `agrupar=periodo\|programa\|universidad\|carrera`. Totales: postulaciones por estado, becarios activos, presupuesto gestionado y desembolsado, y la fecha de los datos. |
| `POST api/reporteria/consolidado-institucional/exportaciones` | `{ periodo, programaId, universidadId, carreraId, agrupar, formato: csv\|pdf }`. Lista al instante (200); si abarca todos los periodos de todos los programas va en segundo plano (202) y Comunicaciones avisa al terminar (FA-1). |
| `GET .../exportaciones/{id}` y `/{id}/archivo` | Estado y descarga; solo para quien la pidió. |

- Cálculo sobre proyecciones (CQRS, RN-23), sin tocar las bases de las otras áreas. Sin datos, todo en cero con los
  filtros elegidos (FA-2).
- Postulaciones: `PostulacionRecibida` (programa, universidad, carrera, `recibidaEn`, `nombrePrograma`) y los cambios de
  estado `PostulacionEnVerificacion`, `EnEvaluacion`, `NoElegible`, `Otorgada`, `Rechazada`, `RechazadaPorDobleBeneficio`
  y `Retirada`, más `OfertaEmitida`. Un evento que llega tarde no pisa un estado más reciente. La bandeja acepta también
  el sobre de Postulaciones (`nombre` y `datos` en vez de `tipo` y `contenido`); hay que agregar
  `http://reporteria:8080/internos/eventos` en sus destinos.
- Becarios activos: becas no suspendidas vigentes en el periodo (una beca cuenta en cada periodo en que estuvo vigente).
  Presupuesto gestionado = suma de aportes (RD-09); como los aportes son por programa, al filtrar o agrupar por
  universidad o carrera queda vacío ("no aplica"). Desembolsado = pagos menos devoluciones.
- Bitácora: `ReporteInstitucionalExportado` (usuario, filtros y formato) y `ExportacionDeReporteFallida`. La consulta
  en pantalla no se registra.
- Acceso: permiso `VerConsolidadoInstitucional` del Área 7 (Dirección) con verificación en dos pasos; un Coordinador o un
  Administrador financiero reciben 403.

## HU-80 · Panel de indicadores

| Ruta | Para qué |
| --- | --- |
| `GET api/reporteria/panel-de-indicadores` | `?periodo=AAAA-N` (vacío = el actual), `programaId`, `universidadId`. Postulantes activos por ciclo, tasa de aprobación, presupuesto por programa y becarios en riesgo, con la hora de los datos. Sin datos: todo en cero y `aviso: "Sin datos para este filtro"` (FA-3). |
| `GET api/reporteria/panel-de-indicadores/{indicador}` | La lista de `postulantes-activos`, `tasa-de-aprobacion`, `presupuesto` o `becarios-en-riesgo` (FA-1). |
| `/hubs/indicadores` (SignalR) | Con el JWT (`?access_token=` en WebSockets). Envía `indicadoresActualizados { actualizadoEn }` cuando las proyecciones aplican eventos nuevos; el portal vuelve a pedir el panel con sus filtros (CA-80.2). |

- Fórmulas: activos = Recibida + En verificación + En evaluación, por ciclo (`cicloId` de `PostulacionRecibida`). Tasa =
  Otorgadas ÷ (Otorgadas + Rechazadas + No elegibles); las retiradas no cuentan y sin decisiones no hay tasa.
  Presupuesto: el último `PresupuestoDelProgramaActualizado` de Programas (total, comprometido, desembolsado),
  disponible = total − comprometido; es del programa, así que con filtro de universidad no se muestra.
- Becarios en riesgo: beca en estado activo (Otorgada, Activa o Suspendida; nunca Concluida ni Revocada) con
  `PermanenciaIncumplida` (se apaga con `PermanenciaCumplida`), `CompromisoNoEntregadoATiempo` (se apaga con
  `CompromisoCargado` o `CompromisoAprobado`) o `ReporteAcademicoNoEntregado` (se apaga con `ReporteAcademicoRecibido`),
  todos con `becaId`.
- El detalle nunca trae datos socioeconómicos: Reportería no los guarda (RD-25, CA-68.2).
- Tiempo real: un servicio en segundo plano revisa cada 2 segundos (`PanelDeIndicadores__SegundosEntreRevisiones`) la
  hora del último evento aplicado y avisa a los paneles abiertos. Si la conexión se cae, el portal muestra "Datos
  actualizados a las HH:MM" con el último `actualizadoEn`, reintenta y al reconectar pide el panel completo (CA-80.6).
- Todo sale del modelo de lectura; el panel nunca consulta las bases de las otras áreas (CA-80.5). Sin bitácora (son
  consultas).
- Acceso: permiso `VerPanelDeIndicadores` del Área 7 (Dirección) con verificación en dos pasos, también al conectarse al
  hub; un Coordinador recibe 403 y el hub le cierra la conexión (FA-4).

## HU-74 (Área 7) · Sesión con dos pasos

Toda ruta protegida responde 401 con `WWW-Authenticate: Bearer error="insufficient_user_authentication"` y
`title: Sesion.SegundoFactorRequerido` si el token es del personal (Coordinador, MiembroDelComite,
AdministradorFinanciero, Direccion, PersonalInterno o la marca `RequiereSegundoFactor`) y su `amr` no trae `otp`
(`Seguridad/SesionConDosPasosMiddleware.cs`). El portal debe llevar a la persona a iniciar sesión de nuevo.
Postulantes, becarios, servicios y rutas anónimas no cambian.

## Estado

- Hecho: HU-70 bitácora de auditoría consolidada e inmutable, HU-71 consulta de la bitácora, HU-72 exportación para auditoría externa, HU-67 consentimiento de presentación, HU-68 reporte de impacto, HU-69 consolidado institucional y HU-80 panel de indicadores.
