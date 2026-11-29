# Tasks — Integración del microservicio Evaluación (Área 2)

## 1. Compatibilidad con SDK .NET 8 (`CS0854`)

- [x] 1.1 Corregir las invocaciones dentro de lambdas con parámetros opcionales en `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/DependencyInjection.cs` (`t => t.Ejecutar(CancellationToken.None)`) y `src/Evaluacion/tests/Ascenso.Evaluacion.Application.Tests/MisEvaluaciones/DeclararTests.cs` (`Validate(...).IsValid`), y verificar que `dotnet build src/Evaluacion/Ascenso.Evaluacion.sln` compila sin errores ni advertencias `CS0854`.

## 2. Puerto `5002`, salud del servicio, Dockerfile y Docker Compose (TDD)

- [x] 2.1 Escribir primero la prueba de API en `src/Evaluacion/tests/Ascenso.Evaluacion.Integration.Tests/Api/EventosInternosApiTests.cs` (o `SaludApiTests.cs`) verificando que `GET /salud` sin token devuelve `200 OK` con `estado = "ok"` y `servicio = "Ascenso.Evaluacion"` sin exponer secretos; confirmar fallo rojo inicial.
- [x] 2.2 Implementar `GET /salud` anónimo en `src/Evaluacion/Ascenso.Evaluacion.Api/Program.cs`, crear `src/Evaluacion/Ascenso.Evaluacion.Api/Properties/launchSettings.json` en `http://localhost:5002`, crear `src/Evaluacion/Dockerfile` multi-stage `.NET 8` siguiendo `src/Programas/Dockerfile`, descomentar y alinear el servicio `evaluacion` en `docker-compose.yml` (`EVALUACION_PORT:-5002:8080`, `POSTGRES_DB: ascenso_evaluacion`) y documentar `EVALUACION_PORT` en `.env.example`; verificar que la prueba de `GET /salud` pasa en verde.

## 3. Publicación HTTP a múltiples destinos (`EVENTOS_DESTINOS`) (TDD)

- [x] 3.1 Escribir pruebas unitarias/integración TDD (con `HttpMessageHandler` simulado) verificando: `PublicadorDeIntegracionHttp.DestinosDesde` parsea múltiples URLs separadas por `,` o `;`, envía el sobre común (`eventoId`, `tipo`, `origen`, `ocurridoEn`, `correlacion`, `contenido`) a todos los destinos, hace fallback a `EVALUACION_EVENTOS_DESTINO_URL` cuando `EVENTOS_DESTINOS` está vacío, registra `PublicadorDeIntegracionEnLog` sin destinos configurados y mantiene `ProcesadoEn == null` en outbox si un destino devuelve error; confirmar rojo inicial.
- [x] 3.2 Actualizar `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Mensajeria/Publicadores.cs`, `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/DependencyInjection.cs` y `.env.example` (incorporando `EVENTOS_DESTINOS` como variable transversal compartida y manteniendo compatibilidad con `EVALUACION_EVENTOS_DESTINO_URL`); verificar que las pruebas pasan en verde.

## 4. Receptor estándar `POST /internos/eventos` (TDD)

- [x] 4.1 Escribir pruebas de API TDD con `WebApplicationFactory` y PostgreSQL real en `src/Evaluacion/tests/Ascenso.Evaluacion.Integration.Tests/Api/EventosInternosApiTests.cs` cubriendo: `401` anónimo, `403` para `MiembroDelComite` o `Coordinador` sin `amr: otp`, `400` con sobre inválido o payload incompleto, `200` con tipo no manejado (`ProgramaDeBecaAprobado` ignorado), enrutamiento e idempotencia por `eventoId` de `OfertaRechazada`, `OfertaExpirada`, `BecaRevocada` (`ProponerSiguienteAlLiberarseCupo`) y `OfertaEmitida` (`RetirarDeListaDeEsperaAlEmitirOferta`); confirmar rojo inicial.
- [x] 4.2 Implementar `src/Evaluacion/Ascenso.Evaluacion.Api/Controllers/EventosInternosController.cs` (`[Route("internos/eventos")]`, `[Authorize(Policy = ClaimsDeAscenso.PoliticaIntegracionDeEventos)]`) delegando en MediatR los comandos de lista de espera e ignorando con `200 OK` los tipos ajenos al Área 2; verificar que todas las pruebas pasan en verde.

## 5. Documentación DDD y verificación integral

- [x] 5.1 Corregir en `docs/ddd/area-2/13-eventos-de-dominio.md` el origen de `BecaRevocada` hacia Área 5 (*Seguimiento de becas*, punto #9 de Unificación de Eventos).
- [x] 5.2 Ejecutar `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln`, comprobar construcción de imagen con `docker build -f src/Evaluacion/Dockerfile src/Evaluacion` y `docker compose config`, y validar el change con `openspec.cmd validate area2-integracion-microservicio --strict`.

## Workflow follow-up

- Archivar el change con `openspec.cmd archive area2-integracion-microservicio --yes` tras finalizar la implementación y verificación completa.
- Abrir el PR de `feature/area2-integracion-microservicio` hacia `develop` (merge a cargo de Sergio).
