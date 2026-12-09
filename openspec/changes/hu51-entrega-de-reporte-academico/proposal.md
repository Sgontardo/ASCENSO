# Proposal: HU-51 Entregar el reporte académico del periodo

## Why

Para comprobar que cada becario sigue cumpliendo las condiciones de permanencia (RF-24), la Fundación necesita que el becario entregue al terminar cada periodo su reporte académico: promedio, materias aprobadas y reprobadas, estado de matrícula y las condiciones propias del programa. Sin ese reporte no hay evaluación de permanencia (HU-54) ni renovación (HU-57).

HU-51 depende del change de primera etapa `area5-primera-etapa-receptor-otorgamiento`, que provee la solución base `Ascenso.GestionDeBecas`, el agregado `Beca` con su nacimiento/activación por eventos de Programas (`OfertaAceptada` y `CompromisoAprobado`), la bitácora inmutable, el outbox y las lecturas de estado para pagos.

## What Changes

- Se incorpora `SeguimientoAcademico` al servicio base `Ascenso.GestionDeBecas`, reutilizando persistencia, bitácora, outbox y el agregado `Beca` de `area5-primera-etapa-receptor-otorgamiento`.
- Al abrirse el periodo de reporte (`PeriodoDeReporteAbierto`) se abre el seguimiento académico de cada beca `Activa`, `Renovada` o `Suspendida` que cubrió ese periodo.
- El Becario entrega su reporte del periodo con todos los datos obligatorios y sus constancias; si lo entrega después de la fecha límite se acepta con la marca de entrega tardía y se alerta al Coordinador.
- Si la universidad ya certificó el reporte, el Becario solo completa las condiciones propias del programa.
- El Becario puede reemplazar su reporte antes de que sea evaluado; la versión anterior se conserva.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `seguimiento`: agrega la apertura del seguimiento académico por periodo y la entrega/corrección del reporte académico del becario sobre la capability creada en `area5-primera-etapa-receptor-otorgamiento`.

## Impact

`area5-primera-etapa-receptor-otorgamiento` provee la solución base, el ciclo de nacimiento/activación de `Beca` (consumiendo eventos de Programas en la primera etapa) y el contrato de lectura de estado para pagos. HU-51 incorpora el seguimiento académico y la entrega de reportes sin depender del traslado posterior de Otorgamiento (segunda etapa).

- **Trazabilidad:** RF-24 · HU-51 (CA-51.1 a CA-51.5, FA-1 a FA-4) · RN-03, RN-14, RD-01, RD-17 · INV-SEG-01, 02, 04.
- **Microservicios:**
  - `Ascenso.GestionDeBecas` incorpora `SeguimientoAcademico` junto al agregado `Beca`.
  - Programas (Área 3) aporta la configuración del programa (`GET /api/programas/{id}/configuracion`). La apertura del periodo de reporte sigue sujeta al contrato D2.
  - Comunicaciones (Área 6A) recibe los eventos (`ReporteAcademicoRecibido`, `ReporteAcademicoTardio`) para enviar avisos y Reportería (Área 6B) consolida la auditoría.
  - Identidad (Área 7 / Keycloak): JWT, rol `Becario` (claim `becarioId`) y calendario académico.
- **Depende de:** `area5-primera-etapa-receptor-otorgamiento`.
- **Alcance:** HU-45 a HU-48 y el traslado de Otorgamiento (HU-34 a HU-39) se atienden en changes separados (segunda etapa).
- **Documentación de referencia:** `docs/ddd/area-5/` (01, 02, 03, 04, 06, 07, 08, 09, 10, 11, 12, 13, 14, 15).
