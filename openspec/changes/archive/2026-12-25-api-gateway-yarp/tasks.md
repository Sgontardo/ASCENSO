## 1. Pruebas primero (TDD — fase roja)

- [x] 1.1 Crear `src/Gateway/Ascenso.Gateway.sln`, `src/Gateway/Directory.Build.props`, esqueleto mínimo compilable de `Ascenso.Gateway.Api` y `src/Gateway/tests/Ascenso.Gateway.Tests/Ascenso.Gateway.Tests.csproj` (xUnit + FluentAssertions + `Microsoft.AspNetCore.Mvc.Testing`) con pruebas siguiendo patrón AAA y nombres de 3 segmentos (`Unidad_Escenario_ResultadoEsperado`) cubriendo: enrutamiento de los 8 clusters (incluido `PathRemovePrefix` en Postulaciones y los 3 hubs `/hubs/*`), reenvío de `Authorization`, generación/propagación de `X-Correlation-Id`, bloqueo `404` de rutas internas/M2M/OTP, preflight CORS con credenciales para SignalR y `GET /salud`.
- [x] 1.2 Ejecutar `dotnet test src/Gateway/Ascenso.Gateway.sln` y confirmar la fase roja esperada antes de completar la implementación.

## 2. Implementación del API Gateway YARP

- [x] 2.1 Implementar `src/Gateway/Ascenso.Gateway.Api/` (`Program.cs`, `appsettings.json`, middleware de bloqueo interno, middleware de `X-Correlation-Id` y logging estructurado sin credenciales, política CORS `PortalWeb`, configuración YARP de los 8 clusters + 3 hubs SignalR y `GET /salud`).
- [x] 2.2 Crear `src/Gateway/Dockerfile` y `src/Gateway/.dockerignore` siguiendo el patrón multi-stage `.NET 8` de `src/Evaluacion/Dockerfile`.

## 3. Integración con Docker Compose, `.env.example` y CI

- [x] 3.1 Activar el servicio `gateway` en `docker-compose.yml` (`${GATEWAY_PORT:-5000}:8080`, destinos internos de Compose para los 8 clusters y `depends_on` con `service_started`), documentar `GATEWAY_PORT=5000` y `GATEWAY_CORS_ORIGENES=` en `.env.example` (sin secretos), y agregar `Gateway` a la matriz `backend` de `.github/workflows/ci.yml`.

## 4. Verificación en pruebas, Docker real y cierre OpenSpec

- [x] 4.1 Ejecutar `dotnet test src/Gateway/Ascenso.Gateway.sln` (0 fallos), `docker compose config --quiet` (OK) y `docker build -f src/Gateway/Dockerfile src/Gateway`; levantar temporalmente el contenedor en `:5000` (o vía `docker compose up -d --build gateway` si el stack está disponible) y probar `GET http://localhost:5000/salud` (`200 OK`), `X-Correlation-Id`, preflight CORS para `http://localhost:3000` y `POST http://localhost:5000/internos/eventos` (`404 Not Found`), limpiando el contenedor temporal si se levantó aislado.
- [x] 4.2 Confirmar cero modificaciones en los 8 microservicios de negocio y en `src/Web`, y cero secretos añadidos.
- [x] 4.3 Validar `openspec validate api-gateway-yarp --strict`, crear `openspec/specs/api-gateway/spec.md` (con `# api-gateway Specification`, `## Purpose` y `## Requirements`, sin `## ADDED Requirements`), marcar todos los checkboxes `[x]`, mover el change a `openspec/changes/archive/2026-12-25-api-gateway-yarp/` y ejecutar `openspec validate --specs` (0 failed).
