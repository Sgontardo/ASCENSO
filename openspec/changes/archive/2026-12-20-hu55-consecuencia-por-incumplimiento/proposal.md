# Proposal: HU-55 Aplicar la consecuencia por incumplimiento

## Why

La decisión sobre el becario debe ser humana, justificada y seguir la política del programa (RD-19). El sistema propone; el Coordinador confirma, ajusta o descarta con justificación (RF-25). Confirmar una suspensión o una revocación cambia el estado legal de la beca, por lo que este change también introduce esas dos operaciones del agregado `Beca`.

## What Changes

- El Coordinador ve la bandeja "Incumplimientos por decidir" con el caso completo (condiciones esperadas y obtenidas, historial de llamados y suspensiones, reporte).
- Puede **confirmar**, **ajustar** (a otra consecuencia del programa) o **descartar** la propuesta, siempre con justificación.
- Confirmar una suspensión deja la beca Suspendida con tipo por incumplimiento, motivo precargado y acción esperada sugerida.
- Confirmar una revocación exige el código de un solo uso y deja la beca Revocada (final e irreversible), con la causa "incumplimiento grave".
- Si la beca cambió de estado mientras tanto (concluida o revocada), la propuesta se cierra como no aplicable.
- Suspender y revocar publican `BecaSuspendida` y `BecaRevocada` hacia los demás servicios.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `seguimiento`: agrega la decisión sobre las consecuencias y las operaciones de suspender y revocar que esta ejecuta.

## Impact

Las consecuencias y los comandos directos de HU-45 y HU-48 comparten la misma máquina de estados. La decisión, la bitácora y el outbox se confirman localmente. Desembolsos, Programas y Evaluación reaccionan según el evento y el estado de sus propios procesos.

- **Trazabilidad:** RF-21, RF-22, RF-25 · HU-55 (CA-55.1 a CA-55.5, FA-1 a FA-4) · RD-19, RN-02, RN-03, RN-11, RN-19 · INV-SEG-08, 09 · INV-BEC-01 a 04, 06, 12.
- **Microservicios:** `Ascenso.GestionDeBecas`; Desembolsos (Área 4) detiene o cancela pagos al recibir los eventos; Programas (Área 3) libera presupuesto y cupo al recibir `BecaRevocada`; Evaluación (Área 2) propone al siguiente de la lista de espera; Conflictos (Área 7); servicio OTP.
- **Alcance:** HU-45 y HU-48 no se especifican como endpoints directos en esta área; aquí solo se ejecutan como parte de la consecuencia (ver `design.md`).
- **Depende de:** HU-51, HU-53 y HU-54.
- **Documentación de referencia:** `docs/ddd/area-5/05`, `06`, `07`, `10`, `11`, `12`, `13`.
