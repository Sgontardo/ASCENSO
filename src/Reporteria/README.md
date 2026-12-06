# Ascenso.Reporteria (Área 6)

Microservicio **Reportería y Cumplimiento: Reportería e Indicadores + Auditoría y Cumplimiento (RF-33 a RF-36 y RF-40, HU-67 a HU-72 y HU-80). Solo lee eventos de los demás servicios; nunca modifica sus datos.**
Sigue la plantilla del Área 2 (`src/Evaluacion`): hexagonal en cuatro proyectos, MediatR con behaviors, EF Core +
PostgreSQL, bitácora local y outbox despachado por Hangfire con el sobre común de eventos.

| | |
|---|---|
| Puerto local | 5008 (`dotnet run`) |
| Base | `ascenso_reporteria` |
| Audiencia del JWT | `reporteria-api` |
| Salud | `GET /salud` |
| Eventos entrantes | `POST /internos/eventos`: guarda cada evento una sola vez en `eventos_recibidos` |

## Estado

Esqueleto: compila, arranca, recibe eventos y tiene la migración inicial. Falta el dominio:

- HU-70/71 bitácora de auditoría inmutable (solo agregar, encadenada por hash) alimentada por los eventos de todos los servicios, y HU-72 exportación para auditoría externa.
- HU-67 consentimiento de presentación, HU-68 reporte de impacto, HU-69 reporte institucional y HU-80 panel de indicadores (proyecciones CQRS).
- Procesar los eventos guardados en `eventos_recibidos`.
