# Proposal: HU-62 Notificaciones automáticas de hitos

## Why

Hoy, para enterarse de lo que pasó con su postulación, su beca o su trabajo pendiente, cada persona tiene que entrar a la plataforma y revisar. RF-29 pide que el sistema avise automáticamente cada hito del proceso de becas (documento rechazado, oferta emitida, desembolso pagado, beca revocada…) indicando qué ocurrió y qué acción se espera, sin que el envío bloquee la operación que lo originó. Es la primera historia del Área 6 y la base de las siguientes: los recordatorios (HU-63), el aviso al comité (HU-64) y las consultas (HU-65, HU-66) reutilizan la notificación, sus canales y su envío en segundo plano.

## What Changes

- Por cada evento del **catálogo de notificaciones** que publican las Áreas 1 a 5 y 7, el sistema crea una notificación para cada destinatario que el catálogo define para ese evento (postulante, becario, personal interno o donante), ligada al evento de origen.
- Cada notificación dice **qué ocurrió**, la **acción esperada** (o "Ninguna" de forma explícita), la **fecha límite** si la acción la tiene y un **enlace** a la pantalla correspondiente. Nunca incluye datos socioeconómicos (RD-27, CA-62.1).
- Se entrega siempre por **correo** y en el **centro de notificaciones** de la plataforma; si el programa del caso tiene otro canal activado (por ejemplo SMS), también por ese canal (FA-3).
- El envío se hace **en segundo plano**: la operación de origen termina sin esperarlo y un hito masivo (miles de notificaciones) no vuelve lenta la plataforma para los demás (FA-2, CA-62.2).
- Una **falla de envío no revierte** el hecho que la originó: se reintenta hasta 3 veces (configurable), se registra el error y, al agotar los reintentos, la notificación queda Fallida y visible en la plataforma (RD-20, FA-1, CA-62.3).
- Cada envío exitoso y cada falla definitiva quedan en el **registro técnico** como `NotificacionEnviada` o `NotificacionFallida`.
- Si el destinatario **no tiene correo válido**, la notificación queda solo en la plataforma y se avisa al Coordinador del programa del caso (FA-4).
- **Sin duplicados:** a lo sumo una notificación por evento de origen, destinatario y tipo, aunque el evento llegue más de una vez (RD-26, FA-5, CA-62.5).
- Si el destinatario tiene la plataforma abierta, la notificación aparece **en tiempo real**, sin recargar (CA-62.4).
- Cada notificación tiene estado **Pendiente, Enviada, Fallida o Leída**; queda Leída cuando su destinatario la abre, y solo su destinatario puede verla.

## Capabilities

### New Capabilities

- `notificaciones`: avisos automáticos de los hitos del proceso de becas a postulantes, becarios, personal interno y donantes (Área 6, BC Comunicaciones). Esta HU agrega los requisitos de la notificación de hitos; la HU-64 agregará el aviso de asignaciones al comité a esta misma capability.

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-29 (notificaciones automáticas) y RF-35 (bitácora, por los avisos al Coordinador).
  - HU-62: CA-62.1 a CA-62.5 y FA-1 a FA-5.
  - Bitácora: `NotificacionEnviada` y `NotificacionFallida` como registro técnico.
  - Reglas RD-20 (falla de envío sin reversión), RD-26 (una notificación por evento, destinatario y tipo) y RD-27 (qué ocurrió y acción esperada).
  - Invariantes I-N1 a I-N4 del agregado `Notificacion`.
  - RNF de rendimiento (envío masivo sin degradar la plataforma), de actualizaciones en tiempo real y de protección de datos personales.
- **Microservicios:**
  - `Ascenso.Comunicaciones` (**nuevo**, primera HU del área), con su estructura hexagonal, su bitácora local y su outbox, que reutilizan las HU-63 a HU-66. Cambios en el dominio:
    - Agregados `Notificacion` (con la entidad `Entrega`) y `PlantillaDeNotificacion`.
    - Value objects `Destinatario`, `ContenidoDeNotificacion`, `AccionEsperada`, `ReferenciaDeEvento` y `Canal`.
    - Servicios `TraductorDeEventosANotificaciones` (ACL con el catálogo) y `ResolutorDeDestinatarios`.
  - Áreas 1 a 5 y 7: deben publicar por outbox los eventos del catálogo con los datos que necesita la notificación (destinatario y, cuando aplique, la fecha límite). Hay que acordar los contratos con cada área (ver `docs/ddd/area-6/15-eventos-de-dominio.md` §3 y §4).
  - Programas y Fondos (Área 3): se consulta el responsable del programa y sus canales adicionales.
  - Identidad y Acceso (Área 7): se consulta el correo de los usuarios internos y el responsable alterno si hay conflicto de interés.
- **Documentación de referencia:** `docs/ddd/area-6/06-agregado-notificacion.md`, `13-value-objects.md`, `14-servicios-fabricas-y-repositorios.md`, `15-eventos-de-dominio.md`, `16-casos-de-uso.md`, `17-consistencia-y-concurrencia.md`, `18-trazabilidad-reglas.md`, `19-arquitectura-hexagonal-y-antipatrones.md` y `20-decisiones-y-supuestos.md`.
