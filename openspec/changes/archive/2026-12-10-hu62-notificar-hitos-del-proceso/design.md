# Design: HU-62 Notificaciones automáticas de hitos

> **Microservicio:** `Ascenso.Comunicaciones` (`src/Comunicaciones`, contexto Comunicaciones). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/notificaciones/spec.md` (requisitos). Es la primera HU del Área 6: todavía no existe código del contexto Comunicaciones en `src/`.

Modelo de referencia:
- `docs/ddd/area-6/06-agregado-notificacion.md` (agregados `Notificacion` y `PlantillaDeNotificacion`, máquina de estados, invariantes I-N1 a I-N5).
- `13-value-objects.md`, `14-servicios-fabricas-y-repositorios.md` (`TraductorDeEventosANotificaciones`, `ResolutorDeDestinatarios`, puertos), `15-eventos-de-dominio.md` §3 (catálogo de eventos que generan notificación) y §4 (eventos que faltan), `17-consistencia-y-concurrencia.md`.
- Reglas en `18-trazabilidad-reglas.md`: RD-20, RD-26 y RD-27.
- Arquitectura y tecnologías en `19-arquitectura-hexagonal-y-antipatrones.md`; decisiones D-A6-01 a D-A6-04 y la inconsistencia 6 (monolito modular vs. microservicios) en `20-decisiones-y-supuestos.md`.

Restricciones:
- Los eventos los publican las Áreas 1 a 5 y 7, que todavía no tienen todos sus contratos. Algunos eventos no llevan aún la fecha límite (ver `15-eventos-de-dominio.md` §4).
- `CLAUDE.md` y `openspec/config.yaml` piden microservicios; el DDD del Área 6 se modeló primero como monolito modular y se actualizó a tres microservicios. Se sigue lo que hizo el Área 2 (`Ascenso.Evaluacion`): tres microservicios para las Áreas 6 y 7, con bitácora local y outbox (inconsistencia 6; decidido el 2026-12-06).
- Las pantallas del centro de notificaciones (Next.js) no son parte de este change.

## Goals / Non-Goals

**Goals:**
- Microservicio `Ascenso.Comunicaciones` con estructura hexagonal (Dominio ← Aplicación ← Infraestructura/Api), su esquema PostgreSQL `comunicaciones`, su bitácora local y su outbox.
- Agregado `Notificacion` con sus invariantes, probado sin base de datos ni proveedor de correo.
- Consumo idempotente de los eventos del catálogo, envío en segundo plano con reintentos y empuje en tiempo real al centro de notificaciones.
- Consultas del centro de notificaciones (no leídas primero) y comando para marcar como leída, con autorización en cada endpoint.

**Non-Goals:**
- Recordatorios de plazos (HU-63) y aviso agrupado de asignaciones al comité (HU-64).
- Consultas de postulantes y becarios (HU-65, HU-66).
- Edición de plantillas por la Dirección: en esta versión vienen sembradas.
- Pantallas de Next.js.

## Decisions

### 1. Agregado `Notificacion`
- Identidad `NotificacionId` (Guid). Clave de idempotencia única `(EventoOrigenId, DestinatarioId, TipoDeNotificacion)` (I-N2, RD-26), respaldada por un índice único en base de datos.
- Fábrica `Crear(evento, destinatario, contenido, canales, ahora)`: nace Pendiente con una `Entrega` Pendiente por cada canal externo. Si el destinatario no tiene correo válido, no se crea la entrega de Correo (I-N4).
- `RegistrarEnvio(canal, ahora)`, `RegistrarFalla(canal, error, maxIntentos)` (3 por defecto, configurable) y `MarcarLeida(usuario, ahora)` (solo el destinatario; idempotente).
- El estado agregado (Pendiente, Enviada, Fallida, Leída) se calcula a partir de las entregas y de `LeidaEn`.

**Patrones:** Aggregate, Factory Method, Value Object, Domain Event.

### 2. Value objects
`Destinatario { Id, Tipo, Nombre, Correo? }` (correo validado al crearse; puede ser nulo), `ContenidoDeNotificacion { QueOcurrio, AccionEsperada, Enlace }`, `AccionEsperada { Descripcion, FechaLimite? }` con `AccionEsperada.Ninguna` explícita (I-N1, RD-27), `ReferenciaDeEvento { Id, Nombre, OcurridoEn }` y `Canal` (Plataforma, Correo, Sms). Son `sealed record` que se validan al nacer y devuelven `Result`.

### 3. Consumo de eventos (ACL)
- Un manejador por evento de integración llama a `NotificarHito(evento)`.
- `TraductorDeEventosANotificaciones`, con el `CatalogoDeNotificaciones` (tabla de `15-eventos-de-dominio.md` §3), convierte el evento en solicitudes de notificación: tipo, destinatarios, qué ocurrió, acción esperada y enlace. Los eventos fuera del catálogo se ignoran.
- `ResolutorDeDestinatarios` obtiene nombre y correo: del evento para postulantes y becarios, del Área 7 para internos y del Área 3 para el responsable del programa (y el alterno si hay conflicto).
- El contenido se arma con `PlantillaDeNotificacion` por tipo y canal; los marcadores (`{programa}`, `{fechaLimite}`…) se validan contra los que el tipo provee. Ninguna plantilla expone datos socioeconómicos (I-N5).

### 4. Envío en segundo plano (Hangfire)
- Crear la notificación y encolar sus envíos ocurre en la transacción del consumo, nunca en la del área de origen (outbox, RD-20, I-N3).
- Un trabajo de Hangfire por entrega envía por `ICanalDeCorreo` (proveedor SMTP/API) o `ICanalSms`. Los hitos masivos se envían por lotes, en una cola separada de la interactiva, para no degradar las pantallas (CA-62.2).
- Reintentos con espera creciente hasta `maxIntentos`; cada falla registra `UltimoError`. Al agotarlos, la entrega queda Fallida y se publica `NotificacionFallida` (FA-1).
- `NotificacionEnviada` y `NotificacionFallida` se escriben en la bitácora local como **registro técnico** (actor Sistema, sin justificación), en la misma transacción que el cambio de la entrega.
- Si la notificación no tiene entrega de Correo por falta de correo válido, se crea un aviso al Coordinador del programa del caso (FA-4).

### 5. Tiempo real (WebSocket / SignalR)
- `IEmisorEnTiempoReal` con un adaptador SignalR: al crear la notificación se empuja al grupo del destinatario. Si no está conectado, no pasa nada: la verá en su centro de notificaciones.
- El hub autentica con el JWT de Keycloak, como la API.

### 6. API y autorización
- `GET /notificaciones` (centro del usuario autenticado, no leídas primero, paginado) y `POST /notificaciones/{id}/leida`.
- El destinatario se toma del JWT, nunca del cuerpo. Una notificación ajena responde como no encontrada.

### 7. Persistencia
EF Core sobre la base `ascenso_comunicaciones`: tablas `notificacion`, `entrega`, `plantilla_de_notificacion`, `outbox` y `bitacora` (solo inserción). Índice único de idempotencia. Migración `Hu62NotificacionesDeHitos`.

## Risks / Trade-offs

- [Eventos sin contrato o sin fecha límite en otras áreas] → Mitigación: acordar los contratos (`15-eventos-de-dominio.md` §4); mientras tanto, el catálogo admite acción sin fecha límite.
- [Un hito masivo satura el proveedor de correo] → Mitigación: lotes, cola separada y límite de envíos por minuto configurable.
- [Duplicados por reentrega del outbox de otra área] → Mitigación: clave única de idempotencia en dominio y en base de datos.
- [Monolito modular vs. microservicios sin validar] → Mitigación: el dominio no cambia; solo cambia el despliegue.

## Open Questions

- Retención de notificaciones leídas (propuesta: 12 meses visibles; `20-decisiones-y-supuestos.md`).
- Proveedor concreto de correo y de SMS.
