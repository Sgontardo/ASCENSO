# Proposal: HU-59 Solicitar una pausa de la beca

## Why

Un becario con licencia médica o retiro temporal autorizado por su universidad no debe perder el beneficio mientras no puede estudiar (RF-27). La pausa la pide el becario y no es lo mismo que una suspensión por incumplimiento (RN-21).

## What Changes

- El Becario solicita una pausa de una beca Activa o Renovada con motivo, fecha de inicio, fecha de fin y un justificante.
- El sistema valida que el inicio no esté en el pasado, que el fin sea posterior, que la duración (incluidas las extensiones) no exceda el máximo del programa y que el justificante sea válido.
- Registra la solicitud Pendiente, guarda el justificante en el almacenamiento de la Fundación y notifica al Coordinador (con urgencia si el inicio es en menos de 3 días).
- Mientras la solicitud está Pendiente, la beca no cambia; el Becario puede retirarla.
- Una extensión es una nueva solicitud: la suma con la anterior no puede superar el máximo.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `seguimiento`: agrega la solicitud de pausa.

## Impact

Gestión de la Beca recibe y retira la solicitud. Programas aporta la duración máxima y Comunicaciones entrega los avisos.

- **Trazabilidad:** RF-27 · HU-59 (CA-59.1 a CA-59.5, FA-1 a FA-5) · RN-21, RN-13, RD-01, RN-03 · INV-BEC-11.
- **Microservicios:** `Ascenso.GestionDeBecas`; Programas (Área 3) como fuente de la pausa máxima; Comunicaciones (Área 6A).
- **Depende de:** HU-51. La decisión sobre la pausa es HU-60.
- **Documentación de referencia:** `docs/ddd/area-5/06`, `08`, `10`, `11`, `13`.
