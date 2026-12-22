## Why

Con los changes `10` a `14` mergeados en `develop` (hasta PR #247), las Áreas 1 a 5 ya exponen sus endpoints internos (`/en-uso`, `/contacto`, `/responsables`, `/auditoria/documentos/{documentoId}`) y tanto `Desembolsos` como `GestionDeBecas` ya envían JWT M2M al consumir `/api/identidad/otp/*`. Sin embargo, las Áreas 6 y 7 aún conservan adaptadores no disponibles fuera de `Development`, `CodigosDeVerificacionController` sigue `[AllowAnonymous]`, `AutorizacionHttp` en Reportería no envía token M2M y quedan pendientes los tres acuerdos de `src/GestionDeBecas/CONTRATOS-PENDIENTES.md` (11 notificaciones del Área 5 en Comunicaciones, contrato D8 en Reportería y clientes M2M faltantes en Keycloak).

Este change (`15a`) cierra esas integraciones reales sin romper los llamadores de Docker Compose. Tras auditar los 11 endpoints `[AllowAnonymous]` señalados en la auditoría integral, solo los 2 de OTP están listos para protegerse de inmediato; los 9 restantes (`/internos/autorizacion/*`, `/internos/usuarios/*`, `GET /api/conflictos-de-interes` y `POST /internos/eventos` en Administración, Comunicaciones y Reportería) aún tienen llamadores salientes sin JWT en las Áreas 1, 2, 3, 5, 6 y 7, por lo que se endurecerán en el change complementario `15b` (`area6-7-endurecimiento-rutas-internas-m2m`).

## What Changes

- **Trazabilidad RF/RNF y contratos:**
  - **RF-30 / HU-62** — Incorporar en `CatalogoDeNotificaciones` de Comunicaciones los 11 eventos pendientes del Área 5 (`src/GestionDeBecas/CONTRATOS-PENDIENTES.md` §2.1): `ConsecuenciaDescartada` (HU-55), `RenovacionRechazada` (HU-57), `RenovacionNoSolicitada`, `SolicitudTardiaAutorizada`, `AvisoDeConclusion`, `BecaConcluida` (HU-58), `PausaSolicitada`, `SolicitudDePausaRetirada` (HU-59), `PausaAprobada`, `PausaRechazada` y `PausaNoAplicada` (HU-60), respetando RD-25.
  - **Tarea 2.2 (contrato §3.1/§3.2)** — Completar `DirectorioDeDestinatariosHttp` en Comunicaciones para resolver `Postulante` y `Becario` contra Área 1 (`GET /internos/personas/{personaId}/contacto`), `TitularDeBeca` vía proyecciones locales (`ExpedienteConocido` / `BecaVigenteParaPlazos`) y `CoordinadorDelPrograma` contra Área 3 (`GET /internos/programas/{programaId}/responsables`), con JWT M2M y caché corta por `(Clase, Id)`.
  - **RF-34 / HU-72 (Tarea 5.3, contrato §7)** — Reemplazar `RecuperadorDeDocumentosNoDisponible` en Reportería por `RecuperadorDeDocumentosHttp`, enrutando los 5 tipos de `TiposDeDocumento` a Áreas 2, 3 y 4 con JWT M2M (`reporteria-auditoria`) y política *fail-soft* hacia `faltantes.csv`.
  - **HU-61 / Contrato D8 (`CONTRATOS-PENDIENTES.md` §2.2)** — Exponer `GET /internos/becas/{becaId}/linea-de-tiempo` en Reportería protegido con `PoliticaServicioInterno` y validación opcional de `azp` (`REPORTERIA_D8_CLIENT_ID`), sin datos bancarios ni textos libres sensibles (RD-25).
  - **RF-37 / HU-74 / HU-41 / HU-43 / HU-48 (contrato §5.4)** — Exigir JWT M2M (`PoliticaServicioInterno` + `ADMINISTRACION_OTP_CLIENTES_PERMITIDOS` opcional) en `POST /api/identidad/otp/emitir` y `POST /api/identidad/otp/validar` de Administración (2 de los 11 endpoints anónimos), y adjuntar `ManejadorTokenDeServicio` (`REPORTERIA_ADMINISTRACION_*`) en `AutorizacionHttp` de Reportería.
  - **RF-38 / HU-78 (Tarea 6.3, contrato §8.1)** — Reemplazar `ConsultaDeUsoDePeriodoNoDisponible` en Administración por `ConsultaDeUsoDePeriodoHttp` contra Áreas 1, 3 y 5 con JWT M2M (`administracion-calendario`) y política *fail-closed* (CA-78.6).
  - **Keycloak y despliegue (`CONTRATOS-PENDIENTES.md` §3 y contrato §5.2)** — Añadir 9 clientes M2M faltantes (sin secretos) en `deploy/keycloak/realm-ascenso.json` y `deploy/keycloak/aprovisionar-demo.ps1`, cablear las nuevas URLs y `client_id` en `docker-compose.yml` y documentar vacías `ADMINISTRACION_OTP_CLIENTES_PERMITIDOS=` y `REPORTERIA_D8_CLIENT_ID=` en `.env.example`.

## Capabilities

### Modified Capabilities

- `calendario-academico`
- `identidad-y-acceso`
- `exportacion-para-auditoria`
- `bitacora-de-auditoria`
- `notificaciones`

## Impact

- **Microservicios modificados:** `Ascenso.Administracion` (`src/Administracion`), `Ascenso.Reporteria` (`src/Reporteria`) y `Ascenso.Comunicaciones` (`src/Comunicaciones`).
- **Infraestructura y configuración:** `deploy/keycloak/realm-ascenso.json`, `deploy/keycloak/aprovisionar-demo.ps1`, `docker-compose.yml` y `.env.example`.
- **Fuera de alcance (sin cambios):** Áreas 1 a 5 (`src/Postulaciones`, `src/Evaluacion`, `src/Programas`, `src/Desembolsos`, `src/GestionDeBecas`), migraciones EF Core (no se requiere ninguna) y secretos en archivos versionados.
- **Estado de endpoints anónimos tras `15a`:** 2/11 cerrados (`/api/identidad/otp/emitir` y `/api/identidad/otp/validar`). Los 9/11 restantes (`/internos/autorizacion/*`, `/internos/usuarios/*`, `GET /api/conflictos-de-interes` y `POST /internos/eventos` en Administración, Comunicaciones y Reportería) permanecen `[AllowAnonymous]` hasta el change `15b` (`area6-7-endurecimiento-rutas-internas-m2m`) para no romper llamadores existentes que aún no envían JWT.
