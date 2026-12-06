# Proposal: HU-51 Entregar el reporte académico del periodo

## Why

Para comprobar que cada becario sigue cumpliendo las condiciones de permanencia (RF-24), la Fundación necesita que el becario entregue al terminar cada periodo su reporte académico: promedio, materias aprobadas y reprobadas, estado de matrícula y las condiciones propias del programa. Sin ese reporte no hay evaluación de permanencia (HU-54) ni renovación (HU-57).

HU-51 depende del change dedicado a la extracción de Otorgamiento. Usa la solución base de Gestión de la Beca y conecta el seguimiento con el otorgamiento y la activación locales.

## What Changes

- Se incorpora `SeguimientoAcademico` al servicio base, reutilizando persistencia, bitácora y outbox.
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

La refactorización de otorgamiento provee la solución y los flujos locales de oferta y compromiso. HU-51 incorpora el seguimiento académico y preserva el contrato de lectura de la beca.

- **Trazabilidad:** RF-24 · HU-51 (CA-51.1 a CA-51.5, FA-1 a FA-4) · RN-03, RN-14, RD-01, RD-17 · INV-BEC-01, 02, 12, 13, 14 · INV-SEG-01, 02, 04.
- **Microservicios:**
  - `Ascenso.GestionDeBecas` aloja `Beca`, `SeguimientoAcademico` y los flujos trasladados de oferta y compromiso.
  - Programas (Área 3) aporta la configuración del programa. La apertura del periodo de reporte sigue sujeta al contrato D2.
  - Desembolsos (Área 4): consume `BecaOtorgada` y `BecaActivada` y **consulta** el estado de la beca. La conmutación conserva las lecturas usadas por HU-42 y HU-43 (D13).
  - Comunicaciones (Área 6A) recibe los eventos para enviar avisos y Reportería (Área 6B) consolida la auditoría.
  - Identidad (Área 7 / Keycloak): JWT, roles y calendario académico.
- **Alcance:** HU-45 a HU-48 se coordinan con el change de refactorización y comparten el agregado `Beca` (ver `design.md`, Non-Goals).
- **Documentación de referencia:** `docs/ddd/area-5/` (01, 02, 03, 04, 06, 07, 08, 09, 10, 11, 12, 13, 14, 15).
