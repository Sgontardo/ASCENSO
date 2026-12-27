# Design

## Context

Ver `proposal.md` para la motivación y trazabilidad. Estado actual verificado en el código:

- `src/Gateway/Ascenso.Gateway.Api/Program.cs` aplica `CorrelacionMiddleware`, `UseCors("PortalWeb")`, `BloqueoSuperficieInternaMiddleware` y `MapReverseProxy()`. Hoy no limpia encabezados `Access-Control-*` devueltos por los clusters destino ni configura `WithExposedHeaders`.
- `src/Gateway/Ascenso.Gateway.Api/appsettings.json` enruta `/api/postulaciones/{**catch-all}` aplicando `PathRemovePrefix: "/api/postulaciones"`; los demás 7 clusters (`/api/evaluacion`, `/api/programas`, `/api/desembolsos`, `/api/seguimiento`, `/api/comunicaciones`, `/api/reporteria`, `/api/identidad`, `/api/calendario`, `/api/conflictos-de-interes`) y los 3 hubs SignalR (`/hubs/notificaciones`, `/hubs/consultas`, `/hubs/indicadores`) conservan su prefijo.
- `BloqueoSuperficieInternaMiddleware` bloquea con `404` los prefijos `/internos`, `/integracion`, `/api/postulaciones/internos`, `/api/postulaciones/integracion` y `/api/identidad/otp`.
- `src/Postulaciones/Ascenso.Postulaciones.Api/Controllers/PostulantesController.cs` solo expone la búsqueda de HU-79 bajo `GET /internos/postulantes/buscar` con `PoliticasDeAutorizacion.BusquedaDePostulantes` (`ServicioInterno` o personal con 2FA).
- `src/Web/next.config.ts` incluye `/internos/postulantes/buscar` en la lista de rewrites y `src/Web/src/features/identidad/api/conflictosApi.ts` llama a `/internos/postulantes/buscar` sobre `/api/postulaciones`.
- `docker-compose.yml` construye y ejecuta `web` apuntando `NEXT_PUBLIC_*` a `:5002`, `:5006`, `:5007`, `:5008`, y `POSTULACIONES_API_URL`, `PROGRAMAS_API_URL`, `DESEMBOLSOS_API_URL`, `GESTION_BECAS_API_URL` directo a cada contenedor.
- `docs/seguridad/matriz-roles.md` registra 321 endpoints (73 en Programas, omitiendo 3 rutas reales de `IntegracionAreas67Controllers.cs`: `ResponsablesDeProgramaController.Obtener`, `ConfiguracionAcademicaController.Obtener`, `PeriodosEnUsoController.EnUso`). `docs/acuerdos/ci-y-proteccion-de-ramas.md` aún menciona 8 soluciones `.NET`.

## Goals / Non-Goals

**Goals:**
- Hacer que el **100% del tráfico HTTP y WebSocket/SignalR del portal web** en Docker Compose atraviese `gateway` (`:5000` desde navegador, `http://gateway:8080` desde rewrites SSR).
- Mantener cerrada la superficie interna/M2M/OTP en el borde del Gateway (`404`) habilitando una ruta pública explícita para HU-79.
- Evitar errores CORS en navegador por encabezados duplicados o falta de `Access-Control-Expose-Headers` (`Content-Disposition`, `X-Correlation-Id`).
- Mantener la documentación (`matriz-roles.md`, `ci-y-proteccion-de-ramas.md`) fiel al código (**325/325** endpoints y **9 soluciones `.NET`**).

**Non-Goals:**
- No cambiar el protocolo de comunicación interna M2M entre microservicios (sigue siendo directo en la red interna de Compose con `client_credentials`).
- No modificar el Push M2M del Mock de Universidad Aliada hacia `gestion-de-becas:5005`.
- No tocar migraciones, contratos de dominio ni los otros 7 microservicios.
- No incluir `compose.firebase.yml` raíz en este change (se decide aparte si aplica).

## Decisions

### D1. Separar la ruta pública HU-79 de la ruta interna M2M en Postulaciones
- En `PostulantesController`, agregar `[HttpGet("postulantes/buscar")]` decorado con `[Authorize(Policy = PoliticasDeAutorizacion.PersonalConSegundoFactor)]` (sin `IgnoreApi`), que envíe `new BuscarPostulantesParaConflictoQuery(termino, programaId, EsServicioInterno: false)`.
- Mantener `[HttpGet("internos/postulantes/buscar")]` intacto con `PoliticasDeAutorizacion.BusquedaDePostulantes` para compatibilidad M2M.
- *Justificación*: principio de mínimo privilegio y separación clara entre superficie pública y superficie interna. El Gateway sigue bloqueando `/api/postulaciones/internos/*` con `404` sin excepciones.
- *Alternativa descartada*: abrir una excepción en `BloqueoSuperficieInternaMiddleware` para `/api/postulaciones/internos/postulantes/buscar` — debilitaría la regla de borde limpio y mezclaría contratos M2M con rutas del navegador.

### D2. Deduplicación de encabezados CORS y `WithExposedHeaders` en el Gateway
- En `src/Gateway/Ascenso.Gateway.Api/Program.cs`:
  - Añadir `.WithExposedHeaders("Content-Disposition", "X-Correlation-Id")` a la política CORS `PortalWeb`.
  - Registrar un transform global de respuesta YARP (`.AddTransforms(...)`) que elimine toda cabecera de respuesta cuyo nombre empiece por `Access-Control-` (insensible a mayúsculas) proveniente del cluster destino, dejando que únicamente el middleware CORS del Gateway emita el conjunto autorizado.
  - Conservar el orden actual: `CorrelacionMiddleware` → `UseCors(PoliticaCorsPortalWeb)` → `BloqueoSuperficieInternaMiddleware` → `MapGet("/salud")` → `MapReverseProxy()`.
- *Justificación*: `Evaluacion`, `Comunicaciones`, `Reporteria` y `Administracion` ya definen sus propias políticas CORS; cuando el navegador llama a `:5000`, el navegador rechaza respuestas con `Access-Control-Allow-Origin` duplicado. En peticiones SignalR WebSocket/negotiate también asegura una única respuesta CORS consistente.
- *Alternativa descartada*: desactivar CORS en los 4 microservicios — rompería el uso directo en desarrollo local sin Gateway.

### D3. Enrutamiento del servicio `web` en `docker-compose.yml` preservando fallbacks locales
- En `services.web.build.args`:
  - `NEXT_PUBLIC_API_URL: ${NEXT_PUBLIC_API_URL:-http://localhost:${GATEWAY_PORT:-5000}}`
  - `NEXT_PUBLIC_COMUNICACIONES_API_URL: ${NEXT_PUBLIC_COMUNICACIONES_API_URL:-http://localhost:${GATEWAY_PORT:-5000}}`
  - `NEXT_PUBLIC_REPORTERIA_API_URL: ${NEXT_PUBLIC_REPORTERIA_API_URL:-http://localhost:${GATEWAY_PORT:-5000}}`
  - `NEXT_PUBLIC_ADMINISTRACION_API_URL: ${NEXT_PUBLIC_ADMINISTRACION_API_URL:-http://localhost:${GATEWAY_PORT:-5000}}`
  - `POSTULACIONES_API_URL: http://gateway:8080/api/postulaciones`
  - `PROGRAMAS_API_URL: http://gateway:8080`
  - `DESEMBOLSOS_API_URL: http://gateway:8080`
  - `GESTION_BECAS_API_URL: http://gateway:8080`
- En `services.web.environment`: repetir los mismos 4 destinos `*_API_URL` apuntando a `gateway:8080`.
- En `services.web.depends_on`: añadir `gateway: { condition: service_started }` conservando las dependencias existentes.
- En `src/Web/next.config.ts`: reemplazar `"/internos/postulantes/buscar"` por `"/postulantes/buscar"` en el array `rutas` de Postulaciones; mantener intactos los fallbacks locales (`http://127.0.0.1:500X`).
- En `src/Web/src/features/identidad/api/conflictosApi.ts`: cambiar `/internos/postulantes/buscar` por `/postulantes/buscar`.
- *Justificación*: `POSTULACIONES_API_URL` necesita el sufijo `/api/postulaciones` porque `next.config.ts` concatena `${postulaciones}${ruta}` (ej. `/convocatorias`), y el Gateway exige `/api/postulaciones/...` antes de aplicar `PathRemovePrefix`. Los otros tres ya incluyen `/api/programas`, `/api/desembolsos` y `/api/seguimiento` en sus rewrites, así que usan la raíz `http://gateway:8080`.
- *Nota sobre SignalR*: `canalSignalR.ts` construye las URLs de hubs a partir de `NEXT_PUBLIC_COMUNICACIONES_API_URL` y `NEXT_PUBLIC_REPORTERIA_API_URL`, por lo que al apuntar ambas a `http://localhost:5000`, los 3 hubs (`/hubs/notificaciones`, `/hubs/consultas`, `/hubs/indicadores`) pasan automáticamente por el Gateway sin tocar `canalSignalR.ts`.

### D4. Autorización JWT/rol por endpoint afectado

| Endpoint | Microservicio | Política | Roles / 2FA | Superficie |
|---|---|---|---|---|
| `GET /postulantes/buscar` (nuevo) | Postulaciones | `PersonalConSegundoFactor` | Personal interno (`Coordinador`, `MiembroDelComite`, `AdministradorFinanciero`, `Direccion`) con `amr=otp` | Pública (vía Gateway `/api/postulaciones/postulantes/buscar`) |
| `GET /internos/postulantes/buscar` (sin cambios) | Postulaciones | `BusquedaDePostulantes` | `ServicioInterno` o personal con `amr=otp` | Interna / M2M (bloqueada con `404` en Gateway) |
| `GET /internos/programas/{programaId:guid}/responsables` | Programas | `CondicionesParaCiclos` | M2M autorizado | Interna (solo inventario en `matriz-roles.md`) |
| `GET /internos/periodos/{codigo}/en-uso` | Programas | `ServicioInterno` | M2M autorizado | Interna (solo inventario en `matriz-roles.md`) |
| `GET /internos/programas/{programaId:guid}/universidades/{universidadId:guid}/configuracion-academica` | Programas | `CondicionesParaCiclos` | M2M autorizado | Interna (solo inventario en `matriz-roles.md`) |

### D5. Patrones y principios aplicados
- **API Gateway / Reverse Proxy** (`YARP`), **Separation of Concerns** (superficie pública vs M2M), **Middleware Pipeline** (correlación, CORS único, bloqueo interno antes del proxy), **CQRS** (reutilización de `BuscarPostulantesParaConflictoQuery` sin duplicar lógica de dominio ni de persistencia).
- No se introducen cambios en `Domain` ni dependencias nuevas; se respeta DDD + Hexagonal.

## Risks / Trade-offs

- [Encabezados CORS eliminados accidentalmente en preflight `OPTIONS`] → El preflight es respondido por `UseCors("PortalWeb")` antes de llegar a YARP, así que el transform de respuesta de YARP solo actúa sobre respuestas que sí fueron proxiadas al backend. Se verificará con pruebas automatizadas en `CorsTests.cs`.
- [Navegador usando bundle antiguo sin reconstruir la imagen `web`] → En Compose `NEXT_PUBLIC_*` y los `rewrites` se fijan al compilar; documentar/verificar con `docker compose build web` durante el ensayo vivo.
- [Conteo de endpoints en `matriz-roles.md` vuelve a quedar desactualizado en futuros cambios] → Al agregar los 3 endpoints omitidos de Programas y el nuevo `GET /postulantes/buscar`, el total queda exacto en **325** (`42` en Postulaciones y `76` en Programas).

## Migration Plan

1. Implementar en la rama `feature/conectar-portal-al-gateway` siguiendo TDD (rojo → verde).
2. Ejecutar pruebas de `Gateway`, `Postulaciones`, `Web` y `docker compose config --quiet`.
3. Verificar en Docker (o reconstruir `gateway` y `web` en el ensayo vivo) que el portal carga y consume `/api/*` y `/hubs/*` por `:5000`, que HU-79 busca por `/api/postulaciones/postulantes/buscar` y que `/api/postulaciones/internos/postulantes/buscar` devuelve `404`.
4. *Rollback*: revertir el PR en Git restaura el enrutamiento directo anterior sin tocar bases de datos ni migraciones.
