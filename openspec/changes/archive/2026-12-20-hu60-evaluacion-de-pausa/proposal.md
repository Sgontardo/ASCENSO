# Proposal: HU-60 Evaluar la solicitud de pausa

## Why

El Coordinador debe poder aprobar o rechazar una pausa para detener los desembolsos solo en casos justificados y sin que la beca se dé por concluida (RF-27, RN-21). Aprobada, la pausa se ejecuta como una suspensión de tipo pausa solicitada en la fecha de inicio.

## What Changes

- El Coordinador ve la bandeja "Pausas por evaluar" (motivo, fechas, duración frente al máximo, justificante y desembolsos que se detendrían).
- Aprobar registra `PausaAprobada`; en la fecha de inicio (de inmediato si es hoy) la beca queda Suspendida con tipo pausa solicitada, acción esperada de reincorporación y fecha de revisión igual a la fecha de fin.
- Rechazar exige motivo y no cambia la beca.
- Si la beca cambió antes del inicio (suspendida por otra causa, revocada o concluida), la pausa no se aplica y se informa al Coordinador.
- La pausa no concluye ni revoca la beca, no cuenta como incumplimiento ni compromete el presupuesto.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `seguimiento`: agrega la evaluación y aplicación de la pausa.

## Impact

Gestión de la Beca suspende al aplicar la pausa, cambia la fecha de revisión en HU-46 y reactiva en HU-47. Desembolsos aplica los efectos financieros. D11 cubre la alerta y D14 la lectura de programados con degradación.

- **Trazabilidad:** RF-27 · HU-60 (CA-60.1 a CA-60.4, FA-1 a FA-3) · RN-02, RN-03, RN-19, RN-21 · INV-BEC-03, INV-BEC-04, INV-BEC-11.
- **Microservicios:** `Ascenso.GestionDeBecas`; Desembolsos (Área 4) detiene los pagos al recibir `BecaSuspendida`; Comunicaciones (Área 6A); Conflictos (Área 7).
- **Depende de:** HU-55 (`Beca.Suspender`) y HU-59 (solicitud).
- **Fuera de este change:** el regreso de la pausa (CA-60.5, paso 7 y FA-5) depende de posponer la revisión (HU-46) y reactivar la beca (HU-47), que no se especifican en esta área.
- **Documentación de referencia:** `docs/ddd/area-5/06`, `10`, `11`, `12`, `13`.
