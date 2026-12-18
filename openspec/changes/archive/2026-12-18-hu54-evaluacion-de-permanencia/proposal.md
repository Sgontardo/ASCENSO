# Proposal: HU-54 Evaluar el cumplimiento de las condiciones de permanencia

## Why

Ningún incumplimiento debe pasar inadvertido (RF-25) y el becario debe saber exactamente qué no cumplió. Con cada reporte completo hay que compararlo con todas las condiciones de permanencia del programa y determinar la consecuencia que corresponde, sin que el sistema suspenda o revoque por sí solo (RD-19).

## What Changes

- Con cada reporte completo, el sistema evalúa todas las condiciones del programa según su tipo (número frente a mínimo o máximo, sí o no, archivo presente, texto presente).
- Registra Cumple o No cumple con la lista de condiciones incumplidas (esperado y obtenido) y cambia el reporte a Evaluado.
- Si no cumple, toma la consecuencia más severa entre las incumplidas (revocación > suspensión > llamado de atención).
- El llamado de atención se aplica solo y no cambia la beca; la suspensión y la revocación quedan como propuesta pendiente para el Coordinador.
- Si hay discrepancia de reporte, evalúa con el de la universidad y advierte al Coordinador; si el reporte se reemplaza antes de aplicar la consecuencia, repite la evaluación y conserva la anterior.
- El becario consulta cada condición incumplida con el valor esperado, el obtenido y el siguiente paso.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `seguimiento`: agrega la evaluación de permanencia y la propuesta de consecuencia.

## Impact

Gestión de la Beca aplica las condiciones de permanencia. Programas proporciona la configuración mediante un contrato interno con identidad de servicio (D5).

- **Trazabilidad:** RF-25 · HU-54 (CA-54.1 a CA-54.6, FA-1 a FA-5) · RD-19, RN-03 · INV-SEG-05, 06, 07.
- **Microservicios:** `Ascenso.GestionDeBecas`; Programas (Área 3) como fuente de las condiciones; Comunicaciones (Área 6A).
- **Depende de:** HU-51 y HU-52 (reportes), HU-53 (entidad `ConsecuenciaPropuesta`). La decisión sobre la propuesta es HU-55.
- **Documentación de referencia:** `docs/ddd/area-5/07`, `08`, `09`, `10`, `13`.
