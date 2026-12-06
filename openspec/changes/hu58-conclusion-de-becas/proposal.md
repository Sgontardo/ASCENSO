# Proposal: HU-58 Concluir las becas sin renovación o con la duración cumplida

## Why

Una beca que no pidió renovación, cuya renovación fue rechazada o que cumplió su duración debe concluir al terminar el periodo, liberando su presupuesto y su cupo sin que nadie tenga que recordarlo (RF-26, RN-19).

## What Changes

- Al cerrar la ventana de renovación, un proceso marca las becas Activas o Renovadas con periodos disponibles y sin solicitud, registra `RenovacionNoSolicitada` y avisa al becario y al Coordinador.
- Al terminar el periodo, concluye las becas sin solicitud, con renovación Rechazada o con la duración cumplida, y registra `BecaConcluida` con su causa.
- No concluye becas con una solicitud Pendiente ni Suspendidas; avisa al Coordinador de estas últimas.
- Si el programa define una excepción, el Coordinador puede autorizar con justificación una solicitud tardía (`SolicitudTardiaAutorizada`).
- Si hay desembolsos programados del periodo, avisa al Administrador financiero y espera un plazo de gracia configurable (5 días por defecto) antes de concluir.
- Concluida es definitiva: no se reactiva ni se renueva.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `seguimiento`: agrega la marca de "sin solicitud", la conclusión de becas y la excepción de solicitud tardía.

## Impact

- **Trazabilidad:** RF-26 · HU-58 (CA-58.1 a CA-58.6, FA-1 a FA-5) · RN-19, RN-20, RN-24, RD-16, RD-18, RN-03 · INV-BEC-02, INV-BEC-10.
- **Microservicios:** `Ascenso.Seguimiento`; Desembolsos (Área 4) cancela pendientes al recibir `BecaConcluida`; Programas (Área 3) libera presupuesto y cupo; Comunicaciones (Área 6); calendario (Área 7).
- **Depende de:** HU-56 y HU-57. Una beca Suspendida no concluye: su resolución (reactivar o revocar) queda fuera de esta área.
- **Documentación de referencia:** `docs/ddd/area-5/06`, `10`, `11`, `12`, `13`, `15`.
