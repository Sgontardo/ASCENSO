# Design — Integración del microservicio Evaluación (Área 2)

## Context

Ver motivación en [proposal.md](proposal.md) y requisitos en [specs/evaluacion/spec.md](specs/evaluacion/spec.md).  
El microservicio `Ascenso.Evaluacion` (Área 2) ya implementa HU-14 a HU-25 sobre PostgreSQL, Keycloak JWT/2FA, EF Core con migraciones, MediatR, Hangfire/Outbox, Testcontainers y NetArchTest. Este diseño cubre los ajustes de infraestructura, empaquetado, compatibilidad de compilación con SDK .NET 8 e interoperabilidad HTTP entre microservicios siguiendo el *Plan de implementación de microservicios* y la *Unificación de nombres de eventos*, tomando como referencia las convenciones activas en `docker-compose.yml` y `src/Programas`.

## Goals / Non-Goals

**Goals:**
- Compilar limpio con SDK .NET 8 eliminando los errores `CS0854` en expresiones lambda.
- Levantar `Ascenso.Evaluacion.Api` en el puerto `5002` en local (`launchSettings.json`), exponer `GET /salud` anónimo, empaquetarlo con `src/Evaluacion/Dockerfile` (.NET 8 multi-stage) y activarlo en `docker-compose.yml` contra `ascenso_evaluacion`.
- Publicar eventos de outbox a múltiples destinos con `EVENTOS_DESTINOS` (manteniendo fallback a `EVALUACION_EVENTOS_DESTINO_URL`).
- Exponer `POST /internos/eventos` recibiendo el sobre común del Área 2 (`{ eventoId, tipo, origen, ocurridoEn, correlacion, contenido }`) con idempotencia, autorización `IntegracionDeEventos` y `200 OK` para tipos no manejados.
- Actualizar el origen de `BecaRevocada` (Área 5) en `docs/ddd/area-2/13-eventos-de-dominio.md`.

**Non-Goals:**
- Apagar las banderas `UsarSimulado` en producción/compose definitivo antes de que existan los endpoints reales de Área 1 y Área 3 (el servicio ya soporta HTTP real por variables `AREA1_*_URL`, `AREA3_PROGRAMAS_URL`, `AREA7_CONFLICTOS_URL` y `KEYCLOAK_URL`; apagar los simulados en compose se coordina al integrar cada área).
- Eliminar `IntegracionEventosController` (`/api/evaluacion/integracion/eventos/...`): se mantiene para conservar compatibilidad con pruebas y clientes existentes mientras se migra a `/internos/eventos`.
- Cambiar la base de datos o agregar migraciones (no se agregan tablas ni columnas; `eventos_procesados` ya existe).

## Decisions

### 1. Compatibilidad estricta con SDK .NET 8 (`CS0854`)
- **Decisión:** pasar argumentos explícitos dentro de expresiones lambda que hoy invocan métodos con parámetros opcionales:
  - En `Ascenso.Evaluacion.Infrastructure/DependencyInjection.cs` (`RegistroDeTrabajosRecurrentes.StartAsync`), cambiar `t => t.Ejecutar()` a `t => t.Ejecutar(CancellationToken.None)` en los 4 trabajos recurrentes Hangfire.
  - En `Ascenso.Evaluacion.Application.Tests/MisEvaluaciones/DeclararTests.cs:137`, sustituir `.TestValidate(...)` dentro de la lambda por `.Validate(...).IsValid` (sin parámetro opcional en expresión).
- **Alternativa descartada:** fijar o degradar comportamiento mediante `global.json` únicamente. Se descarta porque corregir las 2 expresiones elimina el error raíz en cualquier instalación del SDK .NET 8.

### 2. Puerto `5002`, `GET /salud`, `Dockerfile` y `docker-compose.yml`
- **Decisión:**
  - Crear `src/Evaluacion/Ascenso.Evaluacion.Api/Properties/launchSettings.json` con `applicationUrl: "http://localhost:5002"` (perfil `Development`).
  - Exponer `app.MapGet("/salud", () => Results.Ok(new { estado = "ok", servicio = "Ascenso.Evaluacion" })).AllowAnonymous().ExcludeFromDescription();` en `Program.cs` (idéntico al servicio de Programas).
  - Crear `src/Evaluacion/Dockerfile` multi-stage (`mcr.microsoft.com/dotnet/sdk:8.0` → `mcr.microsoft.com/dotnet/aspnet:8.0`, copiando `Directory.Build.props` y los 4 proyectos `Domain`, `Application`, `Infrastructure`, `Api`, restaurando y publicando `Ascenso.Evaluacion.Api.csproj`, `ASPNETCORE_URLS=http://+:8080`, `EXPOSE 8080`, `USER $APP_UID`).
  - Descomentar el servicio `evaluacion` en `docker-compose.yml` siguiendo el patrón de `programas` (`build: ./src/Evaluacion`, `POSTGRES_HOST: postgres`, `POSTGRES_PORT: "5432"`, `POSTGRES_DB: ascenso_evaluacion`, `KEYCLOAK_URL: http://keycloak:8080`, `KEYCLOAK_REALM: ${KEYCLOAK_REALM:-ascenso}`, `KEYCLOAK_AUDIENCIA: ${KEYCLOAK_AUDIENCIA:-evaluacion-api}`, `ports: ["${EVALUACION_PORT:-5002}:8080"]`).
  - Documentar `EVALUACION_PORT=5002` (y las variables ya existentes) en `.env.example` sin secretos.

### 3. Publicación multi-destino `EVENTOS_DESTINOS`
- **Decisión:** evolucionar `Publicadores.cs` y `DependencyInjection.cs`:
  - Leer `EVENTOS_DESTINOS` (`PublicadorDeIntegracionHttp.ClaveDestinos = "EVENTOS_DESTINOS"`): dividir por `,` y `;` con `TrimEntries` y `RemoveEmptyEntries`, validando cada entrada como `Uri(..., UriKind.Absolute)`.
  - Si `EVENTOS_DESTINOS` está vacío, usar `EVALUACION_EVENTOS_DESTINO_URL` como fallback retrocompatible (un único destino).
  - Si ambos están vacíos, registrar `PublicadorDeIntegracionEnLog`.
  - Si hay uno o más destinos, `PublicadorDeIntegracionHttp.Publicar` envía el sobre común (`eventoId`, `tipo`, `origen: "Ascenso.Evaluacion"`, `ocurridoEn`, `correlacion`, `contenido` con enums como texto y UUIDs vía `SerializadorDeEventos`) a **cada destino** con `PostAsJsonAsync(destino, sobre, ct)`. Si alguno responde no-2xx o lanza excepción, el método lanza para que `DespachadorDeOutbox` mantenga `ProcesadoEn == null` y reintente en la siguiente corrida Hangfire (los receptores son idempotentes por `eventoId`).

### 4. Receptor estándar `POST /internos/eventos`
- **Decisión:** agregar `EventosInternosController` en `Ascenso.Evaluacion.Api/Controllers/EventosInternosController.cs`:
  - `[ApiController]`, `[Route("internos/eventos")]`, `[Authorize(Policy = ClaimsDeAscenso.PoliticaIntegracionDeEventos)]`, `[ApiExplorerSettings(IgnoreApi = true)]` (ruta técnica fuera de `/api/evaluacion` para que el gateway YARP no la exponga al frontend).
  - Recibe `SobreRecibido(Guid? EventoId, string? Tipo, string? Origen, DateTimeOffset? OcurridoEn, string? Correlacion, JsonElement? Contenido)`.
  - Si `EventoId` es nulo/vacío o `Tipo` es vacío → `400 Bad Request` (`ProblemDetails`).
  - Despacho por `Tipo` usando `ISender` y reutilizando los comandos idempotentes de HU-24 (`FOR UPDATE` sobre ciclo + `eventos_procesados`):
    - `"OfertaRechazada"`, `"OfertaExpirada"`, `"BecaRevocada"` → extrae `cicloId` (`Guid`) y `montoLiberado` (`decimal`) de `Contenido`, mapea al `MotivoDeLiberacionDeCupo` correspondiente y envía `ProponerSiguienteAlLiberarseCupo` (si faltan campos requeridos en `Contenido` → `400 Bad Request`).
    - `"OfertaEmitida"` → extrae `cicloId` (`Guid`) y `postulacionId` (`Guid`) de `Contenido` y envía `RetirarDeListaDeEsperaAlEmitirOferta` (si faltan campos → `400 Bad Request`).
    - Cualquier otro `Tipo` → registra traza técnica (`ILogger`) y responde `200 OK` (`new { eventoId, procesado = false, ignorado = true, tipo }`) sin lanzar ni fallar para que el servicio emisor no quede reintentando eventos ajenos al Área 2.

### 5. Documentación DDD (Unificación #9)
- **Decisión:** corregir en `docs/ddd/area-2/13-eventos-de-dominio.md` la columna *Origen* de `OfertaRechazada, OfertaExpirada, BecaRevocada`: aclarar que `OfertaRechazada` y `OfertaExpirada` vienen de Programas (Área 3) y **`BecaRevocada` viene de Seguimiento de becas (Área 5)** (ya no A3/A4).

## Risks / Trade-offs

- **Reintento parcial en `EVENTOS_DESTINOS`:** si hay 2 destinos y el primero respondió `200` pero el segundo `500`, el outbox reintentará ambos en la siguiente ejecución; esto es seguro porque todos los receptores (`POST /internos/eventos` y los de otras áreas) deben ser idempotentes por `eventoId` (criterio 6 del plan).
- **Coexistencia de endpoints de integración:** mantener `IntegracionEventosController` (`/api/evaluacion/integracion/eventos/...`) junto a `POST /internos/eventos` evita romper pruebas de integración previas de HU-24 y permite migrar a los emisores sin ventana de corte brusca. Ambos llaman a los mismos comandos MediatR idempotentes.
- **Autenticación en `POST /internos/eventos` dentro de `docker-compose`:** cuando Área 7 exporte el realm `ascenso` con el cliente confidencial y el rol `Integracion`, las llamadas reales entre servicios usarán token `client_credentials`; en desarrollo local/pruebas, `Coordinador` con `amr: otp` también está habilitado por `PoliticaIntegracionDeEventos`.
