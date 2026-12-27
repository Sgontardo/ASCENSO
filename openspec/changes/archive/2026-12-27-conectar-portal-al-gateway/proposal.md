# Proposal

## Why

El API Gateway YARP (`:5000`) ya está implementado, probado (45/45) y verificado en Docker, pero el portal web (`src/Web`) en `docker-compose.yml` todavía llama directo a `:5002`, `:5006`, `:5007` y `:5008`, y sus rewrites SSR en `src/Web/next.config.ts` apuntan directo a `postulacion`, `programas`, `desembolsos` y `gestion-de-becas`. Además, la pantalla de conflictos de interés (HU-79) invoca `/api/postulaciones/internos/postulantes/buscar`, un prefijo bloqueado con `404` por `BloqueoSuperficieInternaMiddleware` en el Gateway. Esta contradicción entre arquitectura documentada y tráfico real es un hallazgo abierto de severidad **ALTO** en la auditoría técnica del 26-12-2026 y debe resolverse antes del ensayo vivo en Docker.

## What Changes

- Exponer en `Ascenso.Postulaciones` la ruta pública autenticada para personal con segundo factor `GET /postulantes/buscar` (`PoliticasDeAutorizacion.PersonalConSegundoFactor`), reutilizando `BuscarPostulantesParaConflictoQuery` con `esServicioInterno: false` y preservando `GET /internos/postulantes/buscar` para integración M2M (que sigue bloqueada en el Gateway).
- Endurecer el manejo CORS en `Ascenso.Gateway.Api`: eliminar los encabezados `Access-Control-*` devueltos por los clusters destino antes de responder al cliente para evitar encabezados duplicados, y exponer `Content-Disposition` y `X-Correlation-Id`.
- Conectar el portal web (`src/Web/src/features/identidad/api/conflictosApi.ts`, `src/Web/next.config.ts`) y `docker-compose.yml` (`web.build.args`, `web.environment` y `web.depends_on`) para que las llamadas del navegador a los 8 microservicios, los 3 hubs SignalR (`/hubs/notificaciones`, `/hubs/consultas`, `/hubs/indicadores`) y los rewrites SSR pasen por el Gateway (`http://localhost:${GATEWAY_PORT:-5000}` desde el navegador y `http://gateway:8080` en la red interna de Compose), manteniendo fallbacks locales cuando se ejecuta fuera de Compose.
- Sincronizar la documentación afectada: agregar los 3 endpoints omitidos de `Ascenso.Programas` (`ResponsablesDeProgramaController.Obtener`, `ConfiguracionAcademicaController.Obtener`, `PeriodosEnUsoController.EnUso`) y la nueva ruta `GET /postulantes/buscar` en `docs/seguridad/matriz-roles.md` (**325/325** exactos), y actualizar `docs/acuerdos/ci-y-proteccion-de-ramas.md` de 8 a **9 soluciones `.NET`** (incluyendo `Gateway`).

### Trazabilidad RF/RNF

- **RF-39 / HU-79** (Conflictos de interés — búsqueda mínima de postulantes para declaración de conflicto sin exponer expediente ni datos socioeconómicos).
- **RF-29 / RF-32 / RF-40** (Entrega en tiempo real de notificaciones, consultas e indicadores a través de los 3 hubs SignalR enrutados por el Gateway).
- **RNF de seguridad y observabilidad** (borde único público en `:5000`, superficie interna `/internos/*`, `/integracion/*` y `/api/identidad/otp/*` cerrada con `404`, CORS controlado sin duplicados y propagación de `X-Correlation-Id`).

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `api-gateway`: Deduplicación de encabezados CORS en respuestas upstream, exposición de `Content-Disposition` y `X-Correlation-Id`, y enrutamiento de `GET /api/postulaciones/postulantes/buscar` manteniendo el bloqueo `404` sobre `/api/postulaciones/internos/postulantes/buscar`.
- `postulaciones`: Nueva ruta pública autenticada `GET /postulantes/buscar` con política `PersonalConSegundoFactor` para HU-79, preservando `GET /internos/postulantes/buscar` para M2M.
- `web-frontend`: Consumo unificado del API Gateway desde `web` en `docker-compose.yml` (navegador, SignalR y rewrites SSR) y cambio de `conflictosApi.ts` y `next.config.ts` para usar `/api/postulaciones/postulantes/buscar`.

## Impact

- **Microservicios y componentes afectados**:
  - `src/Gateway/Ascenso.Gateway.Api/` y `src/Gateway/tests/Ascenso.Gateway.Tests/`
  - `src/Postulaciones/Ascenso.Postulaciones.Api/Controllers/PostulantesController.cs` y pruebas de integración en `src/Postulaciones/tests/Ascenso.Postulaciones.Integration.Tests/`
  - `src/Web/next.config.ts`, `src/Web/src/features/identidad/api/conflictosApi.ts` y pruebas Vitest asociadas
  - `docker-compose.yml` (bloque `services.web`)
  - `docs/seguridad/matriz-roles.md` y `docs/acuerdos/ci-y-proteccion-de-ramas.md`
- **No afectados**: los demás 7 microservicios (`Evaluacion`, `Programas`, `Desembolsos`, `GestionDeBecas`, `Comunicaciones`, `Reporteria`, `Administracion`) no requieren cambios de código; tampoco se modifican migraciones EF Core, `deploy/keycloak/realm-ascenso.json` ni `.env.example`.
- **Compatibilidad**: no es un cambio breaking para consumidores M2M; `GET /internos/postulantes/buscar` permanece intacto. En Compose, al cambiar `NEXT_PUBLIC_*` y los destinos de `rewrites`, es necesario reconstruir la imagen `web` (`docker compose build web`).
