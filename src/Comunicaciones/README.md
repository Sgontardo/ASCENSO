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

## HU-62 · Notificaciones de hitos

Cada evento de otra área que entra por `POST /internos/eventos` queda en `eventos_recibidos`; un trabajo de Hangfire
(cada minuto) lo traduce con `CatalogoDeNotificaciones` (la capa anticorrupción con los nombres y campos reales de los
eventos de las Áreas 2, 3, 4 y 7) y crea una notificación por destinatario, una sola vez por evento.

| | |
|---|---|
| Centro de notificaciones | `GET /api/comunicaciones/notificaciones?pagina=1&tamano=20` (no leídas primero) |
| Marcar leída | `POST /api/comunicaciones/notificaciones/{id}/leida` → 204; una ajena responde 404 |
| Tiempo real | SignalR en `/hubs/notificaciones` con `?access_token=<JWT>`; mensaje `notificacionNueva` |
| Correo | SMTP (`SMTP_*`, `PORTAL_URL`); sin `SMTP_HOST` se escribe en el log. Cola de Hangfire `notificaciones` |
| Reintentos | `Notificaciones__MaximoDeIntentos` (3) con espera de 2, 4, 8… minutos; al agotarse queda `Fallida` en la bitácora |

**Destinatarios.** Los eventos traen solo ids (postulante, becario, usuario, programa). Mientras no exista la consulta
de contactos de las Áreas 1, 3 y 7, en desarrollo se usa el directorio simulado (`DirectorioDeDestinatarios:UsarSimulado`
y la sección `DirectorioSimulado` de appsettings); fuera de desarrollo el evento queda en la bandeja y se reintenta.
Un destinatario sin correo recibe la notificación en el portal y el coordinador del programa recibe un aviso.

## Estado

- Hecho: HU-62.
- Falta: HU-63/64 recordatorios (`Plazo`, `PoliticaDeComunicacion`), HU-65/66 consultas (`Consulta`).
