# Proposal: HU-51 Entregar el reporte académico del periodo

## Why

Para comprobar que cada becario sigue cumpliendo las condiciones de permanencia (RF-24), la Fundación necesita que el becario entregue al terminar cada periodo su reporte académico: promedio, materias aprobadas y reprobadas, estado de matrícula y las condiciones propias del programa. Sin ese reporte no hay evaluación de permanencia (HU-54) ni renovación (HU-57).

Es la primera HU del Área 5 que se especifica. El Área 5 es dueña del agregado `Beca` y no existe todavía el microservicio, así que este change es también el **change base**: crea el servicio, hace nacer la beca desde los eventos del Área 3 (que no tienen HU propia) y expone al Área 4 el estado de la beca para pagos.

## What Changes

- Se crea el microservicio `Ascenso.Seguimiento` (estructura hexagonal, PostgreSQL, bitácora de solo inserción y outbox), que reutilizan las HU-52 a HU-61.
- La beca nace `Otorgada` al aceptarse la oferta (`OfertaAceptada`), pasa a `Activa` al aprobarse el compromiso (`CompromisoAprobado`) o de inmediato si el programa no exige compromiso, y publica `BecaOtorgada` y `BecaActivada`.
- Se expone al Área 4 la consulta de lectura del estado de la beca para pagos.
- Al abrirse el periodo de reporte se abre el seguimiento académico de cada beca que cubrió ese periodo.
- El Becario entrega su reporte del periodo con todos los datos obligatorios y sus constancias; si lo entrega después de la fecha límite se acepta con la marca de entrega tardía y se alerta al Coordinador.
- Si la universidad ya certificó el reporte, el Becario solo completa las condiciones propias del programa.
- El Becario puede reemplazar su reporte antes de que sea evaluado; la versión anterior se conserva.

## Capabilities

### New Capabilities

- `seguimiento`: ciclo de vida de la beca, seguimiento académico, permanencia, renovación, pausa y línea de tiempo (Área 5). Esta HU agrega el nacimiento de la beca, la consulta de estado para pagos y la entrega del reporte; las HU-52 a HU-61 agregarán los suyos a esta misma capability.

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:** RF-24 · HU-51 (CA-51.1 a CA-51.5, FA-1 a FA-4) · RN-03, RN-14, RD-01, RD-17 · INV-BEC-01, 02, 12, 13, 14 · INV-SEG-01, 02, 04.
- **Microservicios:**
  - `Ascenso.Seguimiento` (**nuevo**): agregados `Beca` y `SeguimientoAcademico`, esquema `seguimiento` en PostgreSQL, bitácora y outbox.
  - Programas (Área 3): emite `OfertaAceptada`, `CompromisoAprobado` y `PeriodoDeReporteAbierto`; se consulta su configuración del programa. Consume `BecaOtorgada` y `BecaActivada` y proyecta `ReporteAcademicoRecibido` / `ReporteAcademicoTardio`.
  - Desembolsos (Área 4): consume `BecaOtorgada` y `BecaActivada` y **consulta** el estado de la beca. Sin cambios en esta HU.
  - Comunicaciones y Auditoría (Área 6): consumen los eventos por outbox.
  - Identidad (Área 7 / Keycloak): JWT, roles y calendario académico.
- **Alcance:** HU-45 a HU-48 no se especifican en esta área (ver `design.md`, Non-Goals).
- **Documentación de referencia:** `docs/ddd/area-5/` (01, 02, 03, 04, 06, 07, 08, 09, 10, 11, 12, 13, 14, 15).
