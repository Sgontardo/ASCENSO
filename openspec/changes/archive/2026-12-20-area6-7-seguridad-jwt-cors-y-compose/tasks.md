# Tasks — Seguridad JWT (`ValidIssuers`), CORS SignalR y enrutamiento en Compose

Aplicar con TDD (rojo → verde → refactor) usando `xUnit + NSubstitute + FluentAssertions` (no introducir `Moq`).

## 1. Pruebas TDD (rojo primero)

- [x] 1.1 Crear `src/Comunicaciones/tests/Ascenso.Comunicaciones.Integration.Tests/Seguridad/EmisorDelTokenTests.cs` (siguiendo el patrón de `Administracion`: `COMUNICACIONES_KEYCLOAK_ISSUER` con barra final, respaldo `KEYCLOAK_ISSUER`, deduplicación cuando coincide con el interno y `ValidIssuers == null` sin emisor público).
- [x] 1.2 Crear `src/Comunicaciones/tests/Ascenso.Comunicaciones.Integration.Tests/Seguridad/CorsSignalRTests.cs` probando preflight `OPTIONS` hacia `/hubs/notificaciones/negotiate` y `/hubs/consultas/negotiate` con origen permitido (`http://localhost:3000`, `Access-Control-Allow-Credentials: true`, headers `X-Requested-With` y `X-SignalR-User-Agent`) y con origen no autorizado.
- [x] 1.3 Crear `src/Reporteria/tests/Ascenso.Reporteria.Integration.Tests/Seguridad/EmisorDelTokenTests.cs` (`REPORTERIA_KEYCLOAK_ISSUER` con barra final, respaldo `KEYCLOAK_ISSUER`, deduplicación y caso sin emisor público).
- [x] 1.4 Ejecutar las nuevas pruebas y confirmar que fallan antes de implementar (fase roja TDD).

## 2. Implementación en Comunicaciones y Reportería

- [x] 2.1 Actualizar `src/Comunicaciones/Ascenso.Comunicaciones.Api/Seguridad/ConfiguracionDeSeguridad.cs` para configurar `ValidIssuers` con emisor interno + público (`COMUNICACIONES_KEYCLOAK_ISSUER` ?? `KEYCLOAK_ISSUER`), manteniendo intactos `Audience`, `OnTokenValidated` y `OnMessageReceived`.
- [x] 2.2 Actualizar `src/Comunicaciones/Ascenso.Comunicaciones.Api/Program.cs` para agregar `"X-Requested-With"`, `"X-SignalR-User-Agent"` y `.AllowCredentials()` en la política CORS `FrontendDelPortal`.
- [x] 2.3 Actualizar `src/Reporteria/Ascenso.Reporteria.Api/Seguridad/ConfiguracionDeSeguridad.cs` para configurar `ValidIssuers` con emisor interno + público (`REPORTERIA_KEYCLOAK_ISSUER` ?? `KEYCLOAK_ISSUER`), manteniendo intactos `Audience`, `OnTokenValidated` y `OnMessageReceived`.

## 3. Cableado en Docker Compose y `.env.example`

- [x] 3.1 Actualizar `docker-compose.yml` (`programas`, `comunicaciones`, `reporteria` y `administracion`) con `COMUNICACIONES_KEYCLOAK_ISSUER`, `REPORTERIA_KEYCLOAK_ISSUER`, `AREA7_AUTORIZACION_URL` en `comunicaciones` y los `EVENTOS_DESTINOS` definidos en `design.md` y en `docs/acuerdos/contratos-interareas-areas6-7.md` §10.3.
- [x] 3.2 Documentar `COMUNICACIONES_KEYCLOAK_ISSUER=` y `REPORTERIA_KEYCLOAK_ISSUER=` sin valores en `.env.example` junto a `ADMINISTRACION_KEYCLOAK_ISSUER=`.

## 4. Verificación y archivo del change

- [x] 4.1 Ejecutar pruebas de `Comunicaciones` y `Reporteria` (`dotnet test src/Comunicaciones/Ascenso.Comunicaciones.sln` y `dotnet test src/Reporteria/Ascenso.Reporteria.sln`) y validar la sintaxis de `docker-compose.yml` con `docker compose config --quiet` (si Docker/Testcontainers no estuviera disponible en el entorno, ejecutar al menos `EmisorDelTokenTests`, `CorsSignalRTests` y las suites unitarias/arquitectura e informarlo).
- [x] 4.2 Marcar todos los checkboxes completados en `tasks.md`, verificar que no se agregaron secretos ni referencias a `Moq`, y ejecutar `openspec validate area6-7-seguridad-jwt-cors-y-compose --strict`.
- [x] 4.3 Archivar `area6-7-seguridad-jwt-cors-y-compose` en `openspec/changes/archive/2026-12-20-area6-7-seguridad-jwt-cors-y-compose`, sincronizar los 2 delta specs hacia `openspec/specs/control-de-acceso/spec.md` y `openspec/specs/notificaciones/spec.md` (sin dejar encabezados `## ADDED Requirements`), y ejecutar `openspec validate --specs`.
