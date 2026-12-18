# Proposal: HU-53 Alertar el reporte académico no entregado

## Why

Ningún seguimiento debe depender de que alguien recuerde que un reporte venció (RF-24). Si al vencer la fecha límite no hay reporte del becario ni de la universidad, hay que avisar al becario y al Coordinador y repetir el aviso hasta que llegue o el Coordinador decida.

## What Changes

- Un proceso diario detecta las becas Activas, Renovadas o Suspendidas que cubrieron el periodo y no tienen reporte vencida la fecha límite.
- Por cada una registra `ReporteAcademicoNoEntregado` y avisa al becario qué debe hacer, y al Coordinador con un resumen (días de atraso y enlace).
- Repite el aviso cada 7 días (configurable); al tercero propone al Coordinador la consecuencia del programa.
- No alerta a becas con pausa solicitada que cubre todo el periodo, ni repite avisos ya enviados el mismo día; las alertas se detienen cuando llega el reporte.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `seguimiento`: agrega la alerta del reporte no entregado y la propuesta de consecuencia al tercer aviso.

## Impact

Gestión de la Beca detecta el vencimiento y registra el aviso y la propuesta. Comunicaciones entrega los avisos. La fuente de la consecuencia por falta de reporte queda en D4.

- **Trazabilidad:** RF-24 · HU-53 (CA-53.1 a CA-53.4, FA-1 a FA-4) · RN-14, RN-03 · INV-SEG (propuesta).
- **Microservicios:** `Ascenso.GestionDeBecas`; Comunicaciones (Área 6A) envía los avisos. Los recordatorios previos al vencimiento son del Área 6 (RF-30).
- **Depende de:** HU-51. La decisión sobre la propuesta se toma en HU-55.
- **Documentación de referencia:** `docs/ddd/area-5/07`, `10`, `11`, `12`.
