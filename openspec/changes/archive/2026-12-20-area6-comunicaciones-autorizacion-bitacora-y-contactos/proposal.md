## Why

`docs/acuerdos/contratos-interareas-areas6-7.md` identifica tres brechas críticas P0 dentro de `Ascenso.Comunicaciones` (Área 6A) que impiden cerrar la bitácora consolidada, la autorización dinámica del Área 7 y la resolución real de contactos:

1. **C3 (`RegistroDeBitacora`):** `UnidadDeTrabajo` escribe la fila local en `comunicaciones.bitacora`, pero solo encola el evento de dominio en `outbox`; no publica un mensaje `RegistroDeBitacora` hacia `Ascenso.Reporteria` (§10.1 y §10.2 del acuerdo).
2. **C5 (HU-76 / HU-77):** `ConsultasController` y `PoliticaDeComunicacionController` siguen autorizando por nombres de rol estáticos (`Coordinador`, `AdministradorFinanciero`, `Direccion`) en lugar de permisos dinámicos y alcance consultados al servicio de autorización del Área 7 (§6.1 del acuerdo).
3. **Tarea 2.1 (contactos HTTP):** no existe un adaptador HTTP real para resolver contactos de usuarios mediante `GET /internos/usuarios/{id}/contacto` de `Ascenso.Administracion` con JWT M2M (`comunicaciones-administracion`) y caché corta (§3.1, §3.2 y §5.2 del acuerdo).

## What Changes

- **Bitácora consolidada en outbox (C3):**
  - En `UnidadDeTrabajo.ConfirmarAsync`, encolar en la misma transacción un `MensajeDeOutbox` adicional con `Tipo = "RegistroDeBitacora"` (formato mínimo de §10.1 con `eventoId` de origen) por cada evento de dominio confirmado.
  - En `DespachadorDeOutbox.ProcesarAsync`, publicar los mensajes `RegistroDeBitacora` mediante `IPublicadorDeIntegracion` sin intentar deserializarlos como eventos de dominio locales.
- **Autorización dinámica (C5 · HU-76 / HU-77):**
  - Introducir el puerto `IAutorizacion` (`ContextoDeAcceso`, `PermisosDeComunicaciones`: `ConfigurarComunicacionesDelPrograma` y `ResponderConsultas`, `AutorizacionErrors.NoDisponible`).
  - Implementar `AutorizacionHttp` (sin caché local, fail-closed `503`), `AutorizacionSimulada` (solo `Development`) y `AutorizacionNoDisponible`.
  - Añadir `RolPersonalInterno` y `PoliticaPersonal` en `ClaimsDeAscenso`, `ConfiguracionDeSeguridad` y `ContextoDeUsuarioMiddleware`.
  - Migrar `ConsultasController` (`Bandeja`, `Responder`, `Derivar`), `PoliticaDeComunicacionController` (`GET` y los tres `PUT`), `AccesoAConsultas`, `CasosDeConsultas`, `ManejadoresDeRecordatorios` y `ManejadorDeConsultaDePolitica` a autorización por permiso, alcance y conflictos/alternos (combinando los locales de `IConflictosConocidos` y los del contexto del Área 7).
  - Mantener `404` para `Postulante`/`Becario`/`BecarioA` en consultas ajenas y restringir `AdministradorFinanciero` únicamente a consultas derivadas.
- **Adaptador HTTP de contactos hacia Administración (Tarea 2.1):**
  - Implementar `ProveedorDeTokenDeServicio` y `ManejadorTokenDeServicio` (`client_credentials` con caché por `clientId`, cliente `comunicaciones-administracion`).
  - Implementar `DirectorioDeDestinatariosHttp` resolviendo `ClaseDeDestinatario.Usuario` contra `GET {COMUNICACIONES_ADMINISTRACION_URL}/internos/usuarios/{id}/contacto` (respaldo `AREA7_AUTORIZACION_URL`) con caché corta basada en `IReloj` (`DirectorioDeDestinatarios:CacheSegundos`, 60 s por defecto).
  - Devolver lista vacía en `404` sin cachear; devolver `Integracion.DirectorioDeDestinatariosNoDisponible` ante `401`/`403`/`5xx`/timeout/JSON inválido y para las clases pendientes del Bloque B (`Postulante`, `Becario`, `CoordinadorDelPrograma`, `Rol`).
  - Bloquear tanto `Autorizacion:UsarSimulado` como `DirectorioDeDestinatarios:UsarSimulado` fuera de `Development` en `Program.cs`.
- **Docker Compose:** añadir `COMUNICACIONES_ADMINISTRACION_URL: http://administracion:8080`, `COMUNICACIONES_ADMINISTRACION_CLIENT_ID: ${COMUNICACIONES_ADMINISTRACION_CLIENT_ID:-comunicaciones-administracion}` y `administracion: { condition: service_started }` bajo `comunicaciones` en `docker-compose.yml` (sin secretos ni cambios en otros servicios).
- **Exclusión explícita:** NO se modifica `src/Administracion` ni se quita `[AllowAnonymous]` de `UsuariosInternosController` o `AutorizacionController`, porque `Postulaciones/NombreDeCuentaHttp.cs`, `Desembolsos`, `GestionDeBecas` y `Reporteria` aún llaman sin JWT M2M; ese endurecimiento se coordina en el Change `15`. Tampoco se agregan migraciones de base de datos ni referencias a `Moq`.

## Capabilities

### New Capabilities

_(Ninguna; todas las capacidades amplían specs existentes.)_

### Modified Capabilities

- `bitacora-de-auditoria`: publicación de `RegistroDeBitacora` en el outbox transaccional de `Ascenso.Comunicaciones`.
- `control-de-acceso`: autorización dinámica por permiso, alcance y conflictos/alternos en `ConsultasController` y `PoliticaDeComunicacionController` (incluyendo `PersonalInterno` y rechazo de simulado fuera de `Development`).
- `notificaciones`: resolución HTTP de contactos de usuarios internos contra Administración con JWT M2M, caché corta y manejo fail-soft/reintentable.

## Impact

- Código de producción en `src/Comunicaciones/Ascenso.Comunicaciones.{Api,Application,Infrastructure}/`.
- Pruebas en `src/Comunicaciones/tests/Ascenso.Comunicaciones.{Application,Integration}.Tests/` (estándar `xUnit + NSubstitute + FluentAssertions`, sin añadir `Moq`).
- Infraestructura local en `docker-compose.yml` (únicamente bloque `comunicaciones`).
- Especificaciones OpenSpec en `openspec/specs/{bitacora-de-auditoria,control-de-acceso,notificaciones}/spec.md` al archivar.
- Sin cambios en `src/Administracion`, sin migraciones EF Core, sin secretos y sin cambios en `.env.example` (las variables ya existen vacías desde el Change `03`).
