# Design: HU-64 Notificar al comité sus asignaciones y plazos

> **Microservicio:** `Ascenso.Comunicaciones` (`src/Comunicaciones`, contexto Comunicaciones). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y los specs `notificaciones` y `recordatorios`. Esta HU reutiliza lo que crean la HU-62 (`Notificacion`, canales, envío en segundo plano; PR #19) y la HU-63 (`Plazo`, `PoliticaDeComunicacion`, proceso diario; PR #20). Ninguna está mergeada todavía en develop.

Modelo de referencia:
- `docs/ddd/area-6/06-agregado-notificacion.md` §3 (aviso agrupado al comité) y `07-agregado-plazo-y-politica-de-comunicacion.md` (plazo `RevisionDelComite`, invariante I-P4).
- `15-eventos-de-dominio.md` §3: `EvaluadorAsignado`, `EvaluacionEnviada`, `EvaluacionAnulada`, `EvaluacionAdicionalSolicitada` (Área 2) y `UsuarioDesactivado` (Área 7).
- Change `hu16-asignar-postulaciones-evaluadores` del Área 2: `EvaluadorAsignado` lleva programa, ciclo, postulación, evaluador y fecha límite.

Restricciones:
- El Área 2 publica un `EvaluadorAsignado` por evaluación; el lote no viaja como un solo evento.

## Goals / Non-Goals

**Goals:**
- Aviso único por evaluador y lote, sin datos de postulantes.
- Plazo `RevisionDelComite` por evaluador y ciclo con contador de pendientes.
- Recordatorios a 72 y 24 horas solo con pendientes, con urgencia y copia al Coordinador en el último.
- Antelación del comité configurable por programa.

**Non-Goals:**
- Asignar evaluadores y declarar conflictos (Área 2, HU-16 y HU-17).
- Recordatorios de postulantes y becarios (HU-63).

## Decisions

### 1. Agrupar el lote
- `EvaluadorAsignado` trae el identificador de la operación de asignación (lote). Si el Área 2 no lo agrega, se agrupa por `(CicloId, EvaluadorId)` dentro de una ventana corta (por ejemplo, 1 minuto) con un trabajo diferido de Hangfire.
- `AvisarAsignacionesAlComite(ciclo, asignaciones)` crea una sola `Notificacion` por evaluador con la cantidad y la fecha límite. Clave de idempotencia: `(LoteId, EvaluadorId)`.
- La plantilla solo tiene marcadores `{programa}`, `{ciclo}`, `{cantidad}`, `{fechaLimite}` y `{enlaceBandeja}`: no hay forma de colar datos del postulante (I-N5).

### 2. Plazo `RevisionDelComite`
- Uno por `(CicloId, EvaluadorId)`, abierto con el primer `EvaluadorAsignado`.
- `AjustarPendientes(+1)` con cada asignación; `(−1)` con `EvaluacionEnviada` o `EvaluacionAnulada`. Al llegar a 0 queda Cumplido (FA-1).
- `UsuarioDesactivado` anula los plazos del comité del usuario.
- `EvaluacionAdicionalSolicitada` abre un plazo propio con la fecha límite de esa evaluación (FA-3).

### 3. Recordatorios y urgencia
- `PoliticaDeComunicacion.AntelacionesDelComite` en horas (72 y 24 por defecto), mismas invariantes que las de días.
- El proceso de recordatorios del comité corre cada hora (las antelaciones son en horas). La última antelación marca la notificación como urgente y crea una copia informativa para el Coordinador del programa (I-P4).
- Registro técnico `RecordatorioAlComiteEnviado` en la bitácora local.

### 4. API
`PUT /programas/{programaId}/politica-de-comunicacion/antelaciones-del-comite`, autorizado para el Coordinador responsable o la Dirección.

## Risks / Trade-offs

- [El lote no viaja en el evento] → Mitigación: ventana de agrupación; pedir al Área 2 el `LoteId`.
- [Contador de pendientes desincronizado si se pierde un evento] → Mitigación: outbox con entrega al menos una vez e idempotencia por `EvaluacionId`.

## Open Questions

- Pedir al Área 2 que `EvaluadorAsignado` incluya el identificador del lote de asignación.
