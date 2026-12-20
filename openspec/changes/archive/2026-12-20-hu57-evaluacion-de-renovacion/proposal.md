# Proposal: HU-57 Evaluar la solicitud de renovación

## Why

La renovación no es automática: depende del cumplimiento académico y del presupuesto (RN-20, RF-26). El Coordinador debe poder aprobar solo a quien cumple y con fondos asegurados, y rechazar con motivo a quien no.

## What Changes

- El Coordinador ve la bandeja "Renovaciones por evaluar" con el cumplimiento, el promedio frente al mínimo, la reserva y el historial.
- Aprobar exige permanencia Cumple, promedio ≥ mínimo de renovación, reserva efectiva y ninguna consecuencia pendiente; la beca queda Renovada, suma un periodo cubierto y fija el monto aprobado del nuevo periodo.
- Rechazar exige motivo, libera la reserva y deja la beca encaminada a Concluida: la solicitud queda Rechazada y la beca conserva su estado hasta terminar el periodo en curso.
- Si la reserva sigue pendiente, aprobar vuelve a pedirla y responde "reserva en curso".
- Una solicitud sin reporte evaluado queda "en espera del reporte académico"; cambiar de periodo no interrumpe la beca.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `seguimiento`: agrega la evaluación de la renovación.

## Impact

La evaluación usa la reserva efectiva obtenida en HU-56 o reintenta por HTTP según D6. Revalidar la beca tras la llamada remota. La liberación al rechazar debe recuperarse si falla.

- **Trazabilidad:** RF-26 · HU-57 (CA-57.1 a CA-57.6, FA-1 a FA-5) · RN-02, RN-03, RN-05, RN-20, RN-24, RD-16, RD-18 · INV-BEC-08, INV-BEC-09.
- **Microservicios:** `Ascenso.GestionDeBecas`; Programas (Área 3) ejecuta la liberación que Gestión de la Beca coordina según D6; Desembolsos (Área 4) habilita programar el nuevo periodo con `BecaRenovada`; Comunicaciones (Área 6A); Conflictos (Área 7).
- **Depende de:** HU-54 (evaluación), HU-55 (consecuencias pendientes) y HU-56 (solicitud y reserva).
- **Documentación de referencia:** `docs/ddd/area-5/06`, `09`, `10`, `11`, `12`, `13`.
