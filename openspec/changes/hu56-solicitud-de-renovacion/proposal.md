# Proposal: HU-56 Solicitar la renovación de la beca

## Why

El becario debe poder pedir, dentro de la ventana de renovación, que su beca continúe el siguiente periodo (RF-26). La solicitud compromete presupuesto del programa (RN-05), así que la reserva se pide al Área 3 por eventos y la solicitud queda registrada aun si no hay presupuesto.

## What Changes

- El Becario solicita la renovación de una beca Activa o Renovada dentro de la ventana, si aún quedan periodos de duración disponibles.
- El sistema registra la solicitud "Pendiente de evaluación" para el periodo siguiente y publica `RenovacionSolicitada`; el Área 3 reserva el monto y responde.
- Con `PresupuestoReservado` la solicitud queda con reserva; con `ReservaDePresupuestoRechazada` queda "sin presupuesto reservado" y se advierte al Coordinador.
- Si falta el costo de matrícula del siguiente periodo, la solicitud queda con el monto pendiente de calcular y se alerta a la Dirección.
- No se ofrece renovar con la duración cumplida ni con la beca Suspendida; una solicitud duplicada muestra la existente.
- Se guarda la ventana de renovación recibida por `VentanaDeRenovacionAbierta`.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `seguimiento`: agrega la solicitud de renovación y su reserva de presupuesto.

## Impact

- **Trazabilidad:** RF-26 · HU-56 (CA-56.1 a CA-56.5, FA-1 a FA-6) · RN-05, RN-14, RN-20, RD-16, RD-18 · INV-BEC-07, INV-BEC-15.
- **Microservicios:** `Ascenso.Seguimiento`; Programas (Área 3) reserva y responde; Comunicaciones (Área 6); calendario (Área 7). El recordatorio de cierre de ventana es del Área 6 (RF-30).
- **Depende de:** HU-51 (esqueleto y `Beca`).
- **Documentación de referencia:** `docs/ddd/area-5/06`, `08`, `10`, `11`, `12`, `13`, `15`.
