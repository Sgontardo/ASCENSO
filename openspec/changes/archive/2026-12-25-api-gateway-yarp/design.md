## Context

Los 8 microservicios `.NET 8` operan hoy con sus puertos propios (`5001`–`5008`), con JWT validado individualmente por audiencia en cada API y 321 endpoints documentados en `docs/seguridad/matriz-roles.md`. El bloque `gateway` ya estaba reservado y comentado en `docker-compose.yml` para la Fase 5 usando **YARP** (`:5000`).

## Goals / Non-Goals

**Goals:**
- Unificar REST y WebSockets (SignalR) de los 8 microservicios detrás de `http://localhost:5000`.
- Impedir que rutas internas, M2M o de OTP interno sean accesibles a través del Gateway.
- Mantener la validación JWT independiente en cada microservicio (defensa en profundidad).
- Integrar build, tests, Dockerfile, Compose y CI siguiendo los mismos estándares `.NET 8` del repositorio.

**Non-Goals:**
- No reemplazar ni duplicar la validación de roles/permisos de cada microservicio dentro del Gateway.
- No modificar el código de los 8 microservicios de negocio ni cambiar todavía las URLs de `src/Web` (para no romper pruebas ni la compatibilidad actual de Compose).
- No agregar TLS/certificados de producción ni secretos en el repositorio.

## Decisions

### 1. Estructura de proyectos (`src/Gateway/`)

- `src/Gateway/Ascenso.Gateway.sln`
- `src/Gateway/Directory.Build.props` (alineado con `.NET 8`, `Nullable`, `ImplicitUsings`)
- `src/Gateway/Ascenso.Gateway.Api/Ascenso.Gateway.Api.csproj` (`Yarp.ReverseProxy` versión `2.2.0`)
- `src/Gateway/tests/Ascenso.Gateway.Tests/Ascenso.Gateway.Tests.csproj` (`xUnit`, `FluentAssertions`, `Microsoft.AspNetCore.Mvc.Testing`)
- `src/Gateway/Dockerfile` y `src/Gateway/.dockerignore`: patrón multi-stage idéntico a `src/Evaluacion/Dockerfile` (`mcr.microsoft.com/dotnet/sdk:8.0` → `mcr.microsoft.com/dotnet/aspnet:8.0`, `ASPNETCORE_URLS=http://+:8080`, `EXPOSE 8080`, `USER $APP_UID`).

### 2. Tabla exacta de enrutamiento YARP (8 clusters + 3 hubs SignalR)

| Cluster | Ruta(s) en Gateway | Destino Compose | Destino local (`appsettings.json`) | Transform |
|---|---|---|---|---|
| `postulaciones` | `/api/postulaciones/{**catch-all}` | `http://postulacion:8080` | `http://localhost:5001` | `PathRemovePrefix: "/api/postulaciones"` |
| `evaluacion` | `/api/evaluacion/{**catch-all}` | `http://evaluacion:8080` | `http://localhost:5002` | — |
| `programas` | `/api/programas`, `/api/programas/{**catch-all}` | `http://programas:8080` | `http://localhost:5003` | — |
| `desembolsos` | `/api/desembolsos/{**catch-all}` | `http://desembolsos:8080` | `http://localhost:5004` | — |
| `gestion-de-becas` | `/api/seguimiento/{**catch-all}` | `http://gestion-de-becas:8080` | `http://localhost:5005` | — |
| `comunicaciones` | `/api/comunicaciones/{**catch-all}`, `/hubs/notificaciones/{**catch-all}`, `/hubs/consultas/{**catch-all}` | `http://comunicaciones:8080` | `http://localhost:5006` | — |
| `reporteria` | `/api/reporteria/{**catch-all}`, `/hubs/indicadores/{**catch-all}` | `http://reporteria:8080` | `http://localhost:5008` | — |
| `administracion` | `/api/identidad/{**catch-all}`, `/api/calendario/{**catch-all}`, `/api/conflictos-de-interes/{**catch-all}` | `http://administracion:8080` | `http://localhost:5007` | — |

*(Además incluir coincidencia sin barra final para `/hubs/notificaciones`, `/hubs/consultas` y `/hubs/indicadores` para negociación SignalR).*

### 3. Bloqueo defensivo de superficie interna (Middleware previo a `MapReverseProxy`)

Antes de enrutar con YARP, responder `404 Not Found` a toda petición cuya ruta normalizada (case-insensitive) coincida exactamente o comience por:
- `/internos` / `/internos/`
- `/integracion` / `/integracion/`
- `/api/postulaciones/internos` / `/api/postulaciones/internos/`
- `/api/postulaciones/integracion` / `/api/postulaciones/integracion/`
- `/api/identidad/otp` / `/api/identidad/otp/`

### 4. Correlación, CORS, logging y salud

- **Correlación y log estructurado:** middleware que conserva `X-Correlation-Id` entrante o genera `Guid.NewGuid().ToString("D")`, lo adjunta en request y response, y registra `Metodo`, `Ruta`, `CodigoHttp`, `DuracionMs` y `CorrelacionId` (nunca `Authorization`, cookies ni cuerpos).
- **CORS (`PortalWeb`):** orígenes desde `GATEWAY_CORS_ORIGENES` (o `CORS_ORIGENES_PERMITIDOS`, separados por coma/punto y coma; default `http://localhost:3000`). Permitir cualquier método, cabeceras `Authorization`, `Content-Type`, `X-Correlation-Id`, `X-Requested-With`, `X-SignalR-User-Agent` y `.AllowCredentials()`.
- **Salud (`GET /salud`):** responde `200 OK` con JSON `{ "estado": "Saludable", "servicio": "Ascenso.Gateway.Api", "clusters": ["postulaciones","evaluacion","programas","desembolsos","gestion-de-becas","comunicaciones","reporteria","administracion"] }`.
- **WebSockets:** YARP 2.x soporta WebSockets de forma nativa sobre `MapReverseProxy()` preservando cabeceras de upgrade para los 3 hubs SignalR.

### 5. Compose, `.env.example` y CI

- **`docker-compose.yml`:** activar servicio `gateway` (`build: ./src/Gateway`, `container_name: ascenso-gateway`, `ports: ["${GATEWAY_PORT:-5000}:8080"]`, sobrescribiendo los 8 destinos con `ReverseProxy__Clusters__<cluster>__Destinations__principal__Address`, `GATEWAY_CORS_ORIGENES`, `depends_on` con `service_started` para los 8 servicios).
- **`.env.example`:** añadir `GATEWAY_PORT=5000` y `GATEWAY_CORS_ORIGENES=` (sin secretos).
- **`.github/workflows/ci.yml`:** añadir `{ servicio: Gateway, solucion: src/Gateway/Ascenso.Gateway.sln }` en la matriz `backend`.

## Risks / Trade-offs

- **Rutas de `Postulaciones` sin prefijo `/api/postulaciones`:** si falta `PathRemovePrefix`, todas las peticiones a Postulaciones devolverán `404`. Mitigación: probar explícitamente con un backend HTTP simulado que `GET /api/postulaciones/convocatorias` llega como `GET /convocatorias`.
- **Conflictos de puertos o contenedores ya activos al probar en Docker:** al probar `ascenso-gateway` en `:5000`, usar `docker compose up -d --build gateway` (o contenedor temporal verificando limpieza) sin afectar volúmenes ni datos existentes.
