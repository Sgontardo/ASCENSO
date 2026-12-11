# Proposal: HU-78 Gestionar el calendario académico

## Why

Programas, ciclos de postulación, reportes académicos y renovaciones se ligan a un periodo académico (por ejemplo, 2026-1). RF-38 pide que la Dirección mantenga esa secuencia de periodos y cuál es el actual, que los anteriores sigan consultables y que el cambio de periodo no interrumpa el trabajo en curso (RN-24).

## What Changes

- La Dirección abre **Calendario académico › Nuevo periodo** e ingresa el código con formato AAAA-N (por ejemplo, 2026-2), la fecha de inicio y la de fin.
- El sistema valida que el código no exista, que el inicio sea anterior al fin y que no se solape con otro periodo; guarda el periodo como **Futuro** y registra `PeriodoAcademicoCreado` (CA-78.1). Datos inválidos se rechazan (FA-1, CA-78.2).
- Al llegar la fecha de inicio, el periodo pasa a **Actual**, el anterior a **Anterior**, y se registra `PeriodoActualCambiado`; siempre hay exactamente un periodo Actual (CA-78.3).
- La Dirección puede adelantar el cambio con justificación (FA-2).
- Solo se editan las fechas de un periodo Futuro o la fecha de fin del Actual si no se solapa; un Anterior no se edita (FA-3, `PeriodoAcademicoModificado`).
- Solo se elimina un periodo Futuro sin programas, ciclos ni becas ligados (FA-4, CA-78.6).
- Al cambiar de periodo, renovaciones pendientes, reportes por evaluar y desembolsos programados del anterior siguen su curso (FA-5, CA-78.4). Los periodos anteriores siguen consultables (CA-78.5).
- 30 días antes del fin del periodo Actual, si no existe un Futuro, se avisa a la Dirección (FA-6).

## Capabilities

### New Capabilities

- `calendario-academico`: secuencia de periodos académicos con un único periodo actual, cambios de periodo y consulta histórica (Área 7, BC Calendario).

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-38 (calendario académico).
  - HU-78: CA-78.1 a CA-78.6 y FA-1 a FA-6.
  - Reglas RN-24 (un solo periodo actual; anteriores consultables; el cambio no interrumpe renovaciones), RN-03 (bitácora), RD-16 y RD-18 (renovaciones).
  - Bitácora: `PeriodoAcademicoCreado`, `PeriodoAcademicoModificado`, `PeriodoActualCambiado`.
- **Microservicios:**
  - `Ascenso.Administracion` (**modificado**; contexto Calendario académico), con estructura hexagonal, bitácora local y outbox. Agregado `CalendarioAcademico` con sus periodos.
  - Programas (Área 3), ciclos (Área 1), seguimiento académico y renovaciones (Área 5): guardan el periodo al que pertenecen y consumen `PeriodoActualCambiado` sin cancelar su trabajo en curso; consultan si un periodo tiene elementos ligados antes de eliminarlo.
  - Reportería (Área 6): `PeriodoActualCambiado` dispara los reportes de impacto programados (HU-68).
- **Documentación de referencia:** `docs/ddd/area-7/10-agregado-calendario-academico.md`, `12-value-objects.md`, `14-eventos-de-dominio.md`, `16-consistencia-y-concurrencia.md` y `17-trazabilidad-reglas.md`.
