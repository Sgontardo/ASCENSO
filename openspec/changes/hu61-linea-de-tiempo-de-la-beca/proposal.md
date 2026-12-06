# Proposal: HU-61 Consultar la línea de tiempo de la beca

## Why

El becario y el equipo de la Fundación deben poder ver una línea de tiempo completa de la beca (RF-28): su otorgamiento, la carta y el compromiso, los desembolsos, los reportes y evaluaciones, las renovaciones, suspensiones, pausas y reactivaciones, y su conclusión o revocación. Se construye a partir de la bitácora.

## What Changes

- El Becario consulta la línea de tiempo de su beca, del más antiguo al más reciente, con fecha y hora, qué ocurrió y el documento asociado si aplica.
- Puede filtrar por tipo de evento o por periodo y abrir el detalle de un evento.
- El Coordinador, el Administrador financiero y la Dirección la consultan desde el historial de becas y ven además quién tomó cada decisión y su justificación.
- Cada rol ve solo los detalles que le corresponden; el becario nunca ve la justificación del equipo ni datos sensibles de cuenta.
- Una persona con varias becas elige una; una beca recién otorgada muestra el próximo paso esperado.
- Un becario ajeno o un Coordinador de otro programa reciben acceso denegado.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `seguimiento`: agrega la consulta de la línea de tiempo.

## Impact

La bitácora local aporta carta, compromiso y ciclo de vida. Los hitos financieros pueden provenir de Desembolsos o de la consulta consolidada de Reportería (D8). Correlacionar por `becaId`, deduplicar y preservar la vista parcial.

- **Trazabilidad:** RF-28 · HU-61 (CA-61.1 a CA-61.4, FA-1 a FA-4) · RN-03 y confidencialidad (RNF).
- **Microservicios:** `Ascenso.GestionDeBecas` (consulta de solo lectura); Reportería (Área 6B) consolida la auditoría. Gestión de la Beca aporta carta y compromiso locales y Desembolsos aporta los hitos financieros.
- **Depende de:** HU-51 (bitácora). Los hitos de las demás HU aparecen a medida que se implementan.
- **Documentación de referencia:** `docs/ddd/area-5/10`, `11`, `13`, `15`; `docs/ddd/area-6/15-eventos-de-dominio.md`.
