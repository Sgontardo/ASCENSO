# Proposal: HU-52 Recibir el reporte académico desde la universidad aliada

## Why

Cuando hay convenio de intercambio de datos (RF-24), el seguimiento no debe depender de que cada becario cargue su reporte. La universidad certifica el rendimiento y la matrícula, y su reporte prevalece sobre el declarado por el becario (RD-17).

## What Changes

- Al abrirse el seguimiento del periodo, un proceso programado consulta la API de cada universidad con intercambio de datos y obtiene el reporte de sus becarios.
- Cada respuesta se normaliza a un formato y una escala comunes (8,4/10 = 16,8/20) y se registra con origen Universidad.
- Si el becario ya había entregado un reporte, el de la universidad es el vigente, el del becario se conserva y, si los datos difieren, el caso queda marcado "Discrepancia de reporte".
- Si la API falla (3 intentos espaciados) se alerta al Coordinador y a la Dirección; el becario conserva la vía de HU-51.
- Un becario no reconocido, datos inválidos o un retiro informado generan alertas al Coordinador sin cambiar la beca.
- Se notifica al becario que su universidad certificó el reporte y qué condiciones propias le faltan.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `seguimiento`: agrega la certificación del reporte por la universidad aliada.

## Impact

Programas conserva la configuración de universidades y convenios. Gestión de la Beca ejecuta la consulta y la certificación académica. Comunicaciones entrega los avisos.

- **Trazabilidad:** RF-24 · HU-52 (CA-52.1 a CA-52.6, FA-1 a FA-6) · RD-17, RN-14, RN-03 · INV-SEG-03, INV-SEG-10.
- **Microservicios:** `Ascenso.GestionDeBecas` (puerto `IProveedorEstatusAcademico` y un adaptador por universidad); API simulada de universidad (Postman); Comunicaciones (Área 6A) consume los eventos.
- **Depende de:** HU-51 (seguimiento abierto y reporte del becario).
- **Documentación de referencia:** `docs/ddd/area-5/03`, `07`, `08`, `09`, `10`, `12`.
