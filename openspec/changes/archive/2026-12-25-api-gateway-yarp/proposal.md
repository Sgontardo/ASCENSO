## Why

En `docker-compose.yml` y `docs/acuerdos/base-comun-docker-compose.md` se reservó la Fase 5 para incorporar un **API Gateway con YARP (`:5000`)** como puerta de entrada única a los 8 microservicios y los 3 hubs SignalR. Implementarlo unifica el acceso REST y WebSockets bajo un solo punto de borde, centraliza CORS y `X-Correlation-Id`, y bloquea de forma defensiva toda la superficie interna/M2M antes de alcanzar las APIs.

**Trazabilidad:**
- **Arquitectura / RNF:** Microservicios (`docs/stack-tecnologico.md`), Fase 5 (`docker-compose.yml`), defensa en profundidad con validación JWT por cada microservicio (`RF-37`), trazabilidad (`X-Correlation-Id`, `RN-03`) y tiempo real SignalR (`RF-29`, `RF-32`, `RF-40`).
- **Microservicio(s) afectado(s):** Nuevo servicio de borde `src/Gateway/` (`Ascenso.Gateway.sln`, `Ascenso.Gateway.Api`, `Ascenso.Gateway.Tests`, `Dockerfile`, `.dockerignore`), activación del bloque `gateway` en `docker-compose.yml`, variables vacías/puerto en `.env.example` y nueva entrada `Gateway` en `.github/workflows/ci.yml`. Cero cambios en los 8 microservicios de negocio ni en `src/Web`.

## What Changes

- Creación del proyecto `.NET 8` + `Yarp.ReverseProxy` en `src/Gateway/Ascenso.Gateway.Api` con 8 clusters (uno por microservicio) y enrutamiento de los 3 hubs SignalR (`/hubs/notificaciones`, `/hubs/consultas`, `/hubs/indicadores`), aplicando `PathRemovePrefix: "/api/postulaciones"` para Postulaciones.
- Middleware de bloqueo defensivo en el borde que responde `404 Not Found` a cualquier ruta `/internos/*`, `/integracion/*`, `/api/postulaciones/internos/*`, `/api/postulaciones/integracion/*` o `/api/identidad/otp/*` antes de llegar a YARP.
- Reenvío intacto de la cabecera `Authorization: Bearer` (cada microservicio conserva su propia validación JWT), generación/propagación de `X-Correlation-Id` con logging estructurado sin credenciales, política CORS `PortalWeb` compatible con SignalR y endpoint `GET /salud`.
- Pruebas automatizadas en `src/Gateway/tests/Ascenso.Gateway.Tests` (xUnit + FluentAssertions + `WebApplicationFactory`, TDD AAA 3 segmentos) y verificación real con contenedor Docker en `:5000`.
- Activación de `gateway` en `docker-compose.yml`, documentación de `GATEWAY_PORT=5000` y `GATEWAY_CORS_ORIGENES=` en `.env.example`, y entrada `Gateway` en la matriz `backend` de `.github/workflows/ci.yml`.

## Capabilities

### New Capabilities

- `api-gateway`: Puerta de entrada única con YARP (Reverse Proxy) para los 8 microservicios y hubs SignalR, con bloqueo de superficie interna, CORS y correlación.

### Modified Capabilities

*(Ninguna)*

## Impact

- Nuevos archivos bajo `src/Gateway/`.
- Ediciones puntuales en `docker-compose.yml`, `.env.example` y `.github/workflows/ci.yml`.
- Cero modificaciones en los 8 microservicios de negocio, en `src/Web` (mantiene las 823 pruebas Vitest intactas) y sin secretos.
