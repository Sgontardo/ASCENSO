# Proposal: HU-49 Consultar mi calendario y el estado de mis desembolsos

## Why

El Becario necesita saber cuándo recibirá el dinero y si algo requiere su atención (un pago fallido o devuelto, una suspensión, datos de pago faltantes), en lugar de preguntarlo por correo al equipo de la Fundación.

## What Changes

- El Becario ve, por periodo, el monto aprobado, el total pagado y el pendiente, y cada desembolso con fecha, monto, destinatario ("yo" o "mi universidad") y estado (Programado, Pagado, Fallido, Devuelto, Detenido o Cancelado); si está Pagado, la fecha y la referencia del pago.
- Un desembolso Fallido o Devuelto se resalta con su motivo y la acción esperada (verificar los datos de pago).
- Si la beca está Suspendida, ve sus desembolsos Detenidos, el motivo y lo que debe resolver.
- Si aún no hay calendario, ve qué falta (datos de pago o compromiso) y la acción correspondiente.
- Puede elegir otro periodo para ver su historial. Nunca ve desembolsos de otros becarios.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `desembolsos`: se agregan los requisitos de consulta del calendario y estado de desembolsos del Becario.

## Impact

- **Trazabilidad:** RF-19, RF-20 (necesidad del Becario en el PRD) · HU-49 (CA-49.1 a CA-49.4, FA-1 a FA-4) · RNF de protección de datos personales.
- **Microservicios:**
  - `Ascenso.Desembolsos`: consulta de solo lectura. Sin cambios de dominio, sin eventos.
  - Identidad y Acceso (Área 7): el JWT identifica al Becario (claim exacto pendiente de confirmar con el Área 7, ver `docs/ddd/area-7/19-decisiones-y-supuestos.md`, §3).
- **Documentación de referencia:** `docs/ddd/area-4/11-casos-de-uso.md`, `02-lenguaje-ubicuo.md`, `13-trazabilidad-reglas.md`.