# Proposal — Seguridad JWT (`ValidIssuers`), CORS SignalR y enrutamiento en Compose

## Why

En Docker Compose, Keycloak firma los tokens con el emisor público (`KC_HOSTNAME=http://localhost:8080`), mientras los contenedores consultan las claves JWKS por la red interna (`http://keycloak:8080`). Hoy `Ascenso.Comunicaciones` y `Ascenso.Reporteria` solo aceptan el emisor interno (`Authority`) y rechazan con `401` los tokens del navegador; además, `Comunicaciones` omite `.AllowCredentials()` y los encabezados de SignalR en su política CORS (rompiendo `/hubs/notificaciones` y `/hubs/consultas` desde el portal), y `docker-compose.yml` no cablea `EVENTOS_DESTINOS` de `comunicaciones`, `reporteria`, `administracion` ni de `programas` hacia `reporteria` (bloqueando `OfertaAceptada` y los avisos interáreas definidos en `docs/acuerdos/contratos-interareas-areas6-7.md` §10.3 y §11 #11/#17).

### Trazabilidad RF / RNF

- **RF-29, RF-32 (HU-62 CA-62.4, HU-65 CA-65.2, HU-66 CA-66.1):** tiempo real SignalR con CORS habilitado para credenciales desde el portal.
- **RF-33 a RF-36, RF-40 (HU-67 a HU-72, HU-80):** recepción de `OfertaAceptada` y eventos en `Reporteria`, emisión de avisos hacia `Comunicaciones` y validación de JWT público/interno.
- **RF-37 a RF-39 (HU-73 a HU-79):** emisión de eventos de `Administracion` hacia `Comunicaciones` y `Reporteria` en Docker Compose.
- **RNF:** seguridad (validación estricta de firma, audiencia y emisores exactos), tiempo real e interoperabilidad entre microservicios.

## What Changes

- Agregar soporte de `ValidIssuers` (emisor interno + público vía `COMUNICACIONES_KEYCLOAK_ISSUER` / `KEYCLOAK_ISSUER` y `REPORTERIA_KEYCLOAK_ISSUER` / `KEYCLOAK_ISSUER`) en `Ascenso.Comunicaciones` y `Ascenso.Reporteria`, siguiendo exactamente el patrón de `Ascenso.Administracion`.
- Corregir la política CORS `FrontendDelPortal` en `Ascenso.Comunicaciones` para incluir `"X-Requested-With"`, `"X-SignalR-User-Agent"` y `.AllowCredentials()` (alineada con `Ascenso.Reporteria`).
- Actualizar `docker-compose.yml` con `COMUNICACIONES_KEYCLOAK_ISSUER`, `REPORTERIA_KEYCLOAK_ISSUER`, `AREA7_AUTORIZACION_URL` en `comunicaciones`, y el cableado de `EVENTOS_DESTINOS` de `comunicaciones`, `reporteria`, `administracion` y `programas` (sumando `http://reporteria:8080/internos/eventos`).
- Documentar las variables nuevas sin valores en `.env.example`.
- Agregar pruebas TDD (`xUnit + FluentAssertions`) de emisores JWT en ambos servicios y de preflight CORS para SignalR en `Comunicaciones`.

## Capabilities

### New Capabilities
- *(Ninguna.)*

### Modified Capabilities
- `control-de-acceso`: validación de emisores JWT interno y público en `Ascenso.Comunicaciones` y `Ascenso.Reporteria`.
- `notificaciones`: política CORS con credenciales y encabezados SignalR para los hubs de `Ascenso.Comunicaciones`.

## Impact

- **Microservicios afectados:** `Ascenso.Comunicaciones`, `Ascenso.Reporteria` (código y pruebas); `docker-compose.yml` (`comunicaciones`, `reporteria`, `administracion`, `programas`) y `.env.example`.
- **Sin migraciones de BD ni cambios de secretos.**
- **Referencia contractual:** `docs/acuerdos/contratos-interareas-areas6-7.md` §10.3 y §11 (#11 y #17), y `src/Desembolsos/CONTRATOS-PENDIENTES.md` §3.2.
