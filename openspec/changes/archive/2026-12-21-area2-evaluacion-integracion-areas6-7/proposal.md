## Why

El Área 2 (`Ascenso.Evaluacion`) requiere cerrar sus integraciones pendientes con las Áreas 6 (`Ascenso.Comunicaciones`, `Ascenso.Reporteria`) y 7 (`Ascenso.Administracion`) según el acuerdo congelado `docs/acuerdos/contratos-interareas-areas6-7.md`:

- **Tarea 1.2 (CA-75.5):** consumir `UsuarioDesactivado` desde Administración en `POST /internos/eventos` para desactivar al usuario en los comités donde participe y anular sus evaluaciones pendientes con aviso al Coordinador, conservando las enviadas.
- **Tareas 4.1 y 4.2 (CA-77.7, CA-77.8):** incorporar autorización dinámica por permisos D-A7-08 + verificación en dos pasos (`IAutorizacion`) y soporte de `PersonalInterno`, asegurando que un evaluador solo acceda a sus propias evaluaciones y que `AdministradorFinanciero` no acceda ni modifique rúbricas.
- **Tarea 4.3:** emitir `RegistroDeBitacora` hacia Reportería desde `PublicadorDeIntegracionHttp` sin duplicar filas en `evaluacion.outbox`, con `eventoId` determinista y saneamiento RD-25.
- **Tarea 5.3:** exponer `GET /internos/auditoria/documentos/{documentoId}` protegido con JWT M2M (`Integracion`) para descargar actas de ranking emitido (`ActaDelComite`) y decisiones de casos límite resueltos (`CasoLimiteDelComite`).
- **Enrutamiento en Compose:** conectar `AREA7_AUTORIZACION_URL` y `EVENTOS_DESTINOS` de `evaluacion` y añadir `evaluacion` a `EVENTOS_DESTINOS` de `administracion`.

## What Changes

- **Consumo de `UsuarioDesactivado`:** ampliar `PoliticaIntegracionDeEventos` para aceptar también `ServicioInterno`, añadir `case "UsuarioDesactivado"` en `EventosInternosController` y despachar el comando idempotente `ProcesarUsuarioDesactivado`.
- **Autorización dinámica y 2FA:** introducir `IAutorizacion`, `[RequierePermiso]`, `AutorizacionBehavior`, adaptación opcional de `AlcanceDelProgramaBehavior`, políticas JWT con `PersonalInterno`, adaptadores `AutorizacionHttp` (sin caché entre solicitudes, fail-closed `503`), `AutorizacionSimulada` (solo `Development`) y `AutorizacionNoDisponible`.
- **Bitácora consolidada:** ampliar `PublicadorDeIntegracionHttp` para enviar un segundo `POST` de tipo `RegistroDeBitacora` únicamente hacia Reportería (o `EVALUACION_BITACORA_DESTINO_URL`), consultando `evaluacion.bitacora` por `IServiceScopeFactory?` opcional y saneando campos sensibles RD-25.
- **Documentos de auditoría:** añadir `AuditoriaDocumentosController`, `PoliticaAuditoriaInterna`, `ObtenerDocumentoDeAuditoria`, `ILecturaDeAuditoria`/`LecturaDeAuditoria` y `GeneradorPdfAuditoria` en C# puro (`%PDF-1.4`, sin paquetes NuGet externos).
- **Compose y entorno:** actualizar bloques `evaluacion` y `administracion` en `docker-compose.yml` y añadir variables vacías en `.env.example` (sin secretos).

## Capabilities

### Modified Capabilities
- `evaluacion`: consumo idempotente de `UsuarioDesactivado` (CA-75.5) y endpoint interno de documentos de auditoría PDF (`ActaDelComite` y `CasoLimiteDelComite`).
- `control-de-acceso`: autorización dinámica por permisos D-A7-08 y 2FA en `Ascenso.Evaluacion`, restricción de acceso a evaluaciones propias (CA-77.7) y bloqueo de rúbricas al Administrador financiero (CA-77.8).
- `bitacora-de-auditoria`: emisión de `RegistroDeBitacora` desde `Ascenso.Evaluacion` hacia Reportería con saneamiento RD-25, idempotencia y enrutamiento en Compose.

## Impact y no objetivos

- **Alcance permitido:** `src/Evaluacion/**`, `docker-compose.yml` (solo bloques `evaluacion` y `administracion`), `.env.example` (solo variables vacías) y `openspec/`.
- **Sin migraciones EF Core:** no cambia el esquema de base de datos ni se agregan tablas.
- **Estándar de pruebas:** `xUnit + NSubstitute + FluentAssertions` (+ Testcontainers). Prohibido añadir `Moq`.
- **No objetivos:** no modifica código C# de otros microservicios, no endurece las rutas internas de `Ascenso.Administracion` (eso corresponde al Change `15`), no toca `deploy/keycloak/realm-ascenso.json`, no añade secretos ni modifica otros changes activos (como `area2-cierre-integraciones-y-contratos`).
