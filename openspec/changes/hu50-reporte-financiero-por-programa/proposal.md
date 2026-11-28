# Proposal: HU-50 Generar el reporte de estado financiero por programa

## Why

Hoy no hay una vista consolidada del presupuesto disponible por programa y reportar a un donante toma días de trabajo manual. La Fundación necesita ver por programa el presupuesto comprometido, desembolsado y disponible, considerando becas pendientes, suspendidas y revocadas (RF-23), y exportarlo para la Dirección y los donantes.

## What Changes

- El Administrador financiero, la Dirección o el Coordinador responsable generan el reporte por programa (uno o todos), periodo y, opcionalmente, donante.
- El reporte muestra: presupuesto total y aportes por donante, comprometido con su desglose, desembolsado (pagados menos devueltos), disponible, becas por estado, montos liberados por revocación y desembolsos Fallidos o Devueltos sin resolver, con la fecha y hora de corte.
- Se exporta en CSV y PDF, sin nombres, identificaciones ni datos socioeconómicos de becarios.
- Un reporte grande (todos los programas o varios periodos) se genera en segundo plano y el usuario recibe un aviso cuando termina.
- El Coordinador solo puede generar el reporte de sus programas. Se registra `ReporteFinancieroExportado`.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `desembolsos`: se agregan los requisitos de reporte de estado financiero por programa.

## Impact

- **Trazabilidad:** RF-23 · HU-50 (CA-50.1 a CA-50.5, FA-1 a FA-5) · reglas RN-04, RN-05, RN-12, RN-03, RN-22 · RNF de procesamiento en segundo plano y consultas sin afectar lo transaccional.
- **Microservicios:**
  - `Ascenso.Desembolsos`: consulta, exportación y trabajo en segundo plano. Sin cambios de dominio.
  - Programas y presupuesto (Área 3): **se consulta** el presupuesto total, los aportes por donante y el comprometido por categoría (`IPresupuestoProgramaPort.ObtenerResumen`; hoy el contrato publicado en Área 3 solo cubre reservas y movimientos de desembolso, por lo que esta ampliación queda por acordar).
  - Comunicaciones (Área 6): aviso al terminar un reporte en segundo plano (`ReporteFinancieroListo`, pendiente de incorporar al catálogo del Área 6).
- **Documentación de referencia:** `docs/ddd/area-4/11-casos-de-uso.md`, `12-consistencia-y-concurrencia.md`, `13-trazabilidad-reglas.md`.