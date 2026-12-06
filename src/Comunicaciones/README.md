# Ascenso.Comunicaciones (Área 6)

Microservicio **Comunicaciones (RF-29 a RF-32, HU-62 a HU-66): notificaciones de hitos, recordatorios de vencimiento, avisos al comité, consultas a la Fundación y tiempo real (SignalR).**
Sigue la plantilla del Área 2 (`src/Evaluacion`): hexagonal en cuatro proyectos, MediatR con behaviors, EF Core +
PostgreSQL, bitácora local y outbox despachado por Hangfire con el sobre común de eventos.

| | |
|---|---|
| Puerto local | 5006 (`dotnet run`) |
| Base | `ascenso_comunicaciones` |
| Audiencia del JWT | `comunicaciones-api` |
| Salud | `GET /salud` |
| Eventos entrantes | `POST /internos/eventos`: guarda cada evento una sola vez en `eventos_recibidos` |

## Estado

Esqueleto: compila, arranca, recibe eventos y tiene la migración inicial. Falta el dominio:

- HU-62 notificaciones (`Notificacion`, `PlantillaDeNotificacion`), HU-63/64 recordatorios (`Plazo`, `PoliticaDeComunicacion`), HU-65/66 consultas (`Consulta`).
- Procesar los eventos guardados en `eventos_recibidos` (catálogo en `docs/ddd/area-6/15-eventos-de-dominio.md`).
- Hub de SignalR para el centro de notificaciones y la mensajería.
