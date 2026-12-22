## Why

Tras cerrar los 2 endpoints de OTP en el change `15a` (PR #248, `b53c1e8`), quedan exactamente **9 endpoints internos `[AllowAnonymous]`** en las Áreas 6 y 7 (hallazgo crítico #1 de la Auditoría al 100 %):

- **Administración (7 endpoints):**
  - `GET /internos/autorizacion/contexto/{usuarioId:guid}`
  - `POST /internos/autorizacion/decidir`
  - `POST /internos/autorizacion/accesos-denegados`
  - `GET /internos/usuarios/{id:guid}/permisos`
  - `GET /internos/usuarios/{id:guid}/contacto`
  - `GET /api/conflictos-de-interes?declaranteId=&postulanteId=`
  - `POST /internos/eventos`
- **Comunicaciones (1 endpoint):** `POST /internos/eventos`
- **Reportería (1 endpoint):** `POST /internos/eventos`

Para cerrar estos 9 endpoints sin romper Docker Compose ni los flujos interáreas, es obligatorio cablear primero los JWT M2M salientes faltantes en las Áreas 1, 2, 3, 5, 6 y 7 y provisionar los 7 clientes M2M de eventos (`*-eventos`) en Keycloak. (`Ascenso.Desembolsos` ya tiene todo su M2M cableado desde el change `13` y solo recibe `DESEMBOLSOS_EVENTOS_CLIENT_ID` en Compose).

## What Changes

- **Trazabilidad RF/RNF:**
  - **RF-37 / HU-74 / HU-77 / RD-23** — Proteger los 9 endpoints internos restantes con `PoliticaServicioInterno` (audiencia propia del servicio y rol `Integracion` o `ServicioInterno`, sin exigir 2FA a cuentas de servicio), logrando **11/11** endpoints internos cerrados.
  - **RF-39 / HU-79** — Exigir JWT M2M en `GET /api/conflictos-de-interes` y adjuntar Bearer desde `Evaluacion` y `GestionDeBecas`.
  - **HU-70 / HU-71** — Exigir JWT M2M en `POST /internos/eventos` de Administración, Comunicaciones y Reportería, y cablear `ManejadorTokenDeServicio` / `AutenticacionDeServicio` en los publicadores de outbox de los 7 servicios restantes.
- **Llamadores hacia Administración cableados con JWT M2M:**
  - `Postulaciones`: `NombreDeCuentaHttp` (`POSTULACIONES_ADMINISTRACION_*`).
  - `Evaluacion`: `ConflictosDelCoordinadorHttp` (`EVALUACION_ADMINISTRACION_*`).
  - `GestionDeBecas`: los 6 `HttpClient` hacia `AREA7_AUTORIZACION_URL` / `AREA7_CONFLICTOS_URL` (`GESTION_BECAS_IDENTIDAD_*`).
- **Publicadores de outbox cableados con JWT M2M hacia `POST /internos/eventos`:**
  - `Postulaciones`, `Evaluacion`, `Programas`, `GestionDeBecas`, `Comunicaciones`, `Reporteria` y `Administracion`.
- **Keycloak, Compose y entorno:**
  - Añadir los 7 clientes `*-eventos` (sin propiedad `secret`) y sus cuentas de servicio en `deploy/keycloak/realm-ascenso.json` y `deploy/keycloak/aprovisionar-demo.ps1`.
  - Cablear los `*_CLIENT_ID` por defecto en `docker-compose.yml` para los 8 servicios.
  - Documentar vacías las 14 variables `*_EVENTOS_CLIENT_ID=` y `*_EVENTOS_CLIENT_SECRET=` en `.env.example`.

## Capabilities

### Modified Capabilities

- `control-de-acceso`
- `identidad-y-acceso`

## Impact

- **Receptores endurecidos:** `Ascenso.Administracion`, `Ascenso.Comunicaciones`, `Ascenso.Reporteria`.
- **Llamadores M2M actualizados:** `Ascenso.Postulaciones`, `Ascenso.Evaluacion`, `Ascenso.Programas`, `Ascenso.GestionDeBecas`, `Ascenso.Administracion`, `Ascenso.Comunicaciones`, `Ascenso.Reporteria`. (`Ascenso.Desembolsos` sin cambios de código C#).
- **Infraestructura:** `deploy/keycloak/realm-ascenso.json`, `deploy/keycloak/aprovisionar-demo.ps1`, `docker-compose.yml`, `.env.example`. Sin migraciones EF Core ni secretos en archivos versionados.
- **Rutas públicas que legítimamente conservan `[AllowAnonymous]`:** `/salud`, `/api/calendario/*` (datos no sensibles según contrato §5.3), `CuentasController` (registro y recuperación de cuenta) y el enlace público con token firmado de `ReportesDeImpactoController` (donantes externos). Cero endpoints internos quedan anónimos tras este change.
