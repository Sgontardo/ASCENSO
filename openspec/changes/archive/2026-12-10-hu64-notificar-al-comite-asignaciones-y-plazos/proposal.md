# Proposal: HU-64 Notificar al comité sus asignaciones y plazos

## Why

Cuando el Coordinador asigna postulaciones a los evaluadores (HU-16), cada evaluador necesita saber cuántas le tocaron y para cuándo, y que se lo recuerden antes del cierre de la revisión si todavía tiene evaluaciones sin enviar. Si no, las evaluaciones llegan tarde y el ciclo se atrasa (RF-31). Un aviso por cada postulación saturaría al evaluador, así que el aviso se agrupa por lote, y los recordatorios solo van a quien tiene pendientes (RD-21).

## What Changes

- Al registrarse una o varias asignaciones (HU-16), el sistema agrupa por evaluador y le envía **un solo aviso** con el programa, el ciclo, la cantidad de postulaciones asignadas, la fecha límite de revisión y el enlace a su bandeja, sin datos socioeconómicos ni nombres de postulantes (CA-64.1).
- El evaluador sustituto de una reasignación recibe su propio aviso con la fecha límite (FA-2).
- A 72 horas del cierre, el proceso programado recuerda a los evaluadores con evaluaciones Asignadas o En borrador, con la cantidad pendiente (CA-64.2). A 24 horas repite la verificación y envía un recordatorio de **urgencia**, con copia informativa al Coordinador (CA-64.4).
- Quien ya envió todas sus evaluaciones no recibe recordatorios (FA-1, CA-64.3).
- Una evaluación adicional por discrepancia (HU-22) usa su propia fecha límite (FA-3).
- El Coordinador puede cambiar las horas de antelación del comité de su programa (FA-4).
- Cada recordatorio queda registrado como `RecordatorioAlComiteEnviado`.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `notificaciones` (la crea la HU-62): se agrega el aviso agrupado de asignaciones al comité.
- `recordatorios` (la crea la HU-63): se agregan los recordatorios al comité con pendientes, la urgencia a 24 horas y la antelación del comité por programa.

## Impact

- **Trazabilidad:**
  - RF-31 (avisos y recordatorios al comité).
  - HU-64: CA-64.1 a CA-64.4 y FA-1 a FA-4.
  - Reglas RD-21 (sin recordatorio de tareas cumplidas) y RD-20 (una falla de envío no revierte nada).
  - Invariantes I-N5 (sin datos socioeconómicos) de `Notificacion` e I-P4 de `Plazo`.
  - Bitácora: `RecordatorioAlComiteEnviado`.
- **Microservicios:**
  - `Ascenso.Comunicaciones` (**modificado**; lo crean las HU-62 y HU-63). Cambios en el dominio:
    - Caso de uso `AvisarAsignacionesAlComite` sobre `Notificacion`.
    - `Plazo` de tipo `RevisionDelComite` con contador de pendientes.
    - `PoliticaDeComunicacion` gana `AntelacionesDelComite` en horas (por defecto 72 y 24).
  - `Ascenso.Evaluacion` (Área 2): publica por outbox `EvaluadorAsignado` (con la fecha límite), `EvaluacionEnviada`, `EvaluacionAnulada` y `EvaluacionAdicionalSolicitada`. El contrato ya está previsto en el change de la HU-16.
  - Identidad y Acceso (Área 7): `UsuarioDesactivado` anula los plazos del comité de ese usuario.
- **Documentación de referencia:** `docs/ddd/area-6/06-agregado-notificacion.md` §3, `07-agregado-plazo-y-politica-de-comunicacion.md`, `15-eventos-de-dominio.md` §3 y `18-trazabilidad-reglas.md`.
