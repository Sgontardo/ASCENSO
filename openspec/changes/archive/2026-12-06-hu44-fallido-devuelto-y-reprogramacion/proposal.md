# Proposal: HU-44 Registrar un desembolso fallido o devuelto y reprogramarlo

## Why

Un pago puede no salir (transferencia fallida) o regresar (cuenta inexistente, titular distinto). La contabilidad del programa debe reflejar el dinero que realmente llegó (RF-20): un desembolso fallido o devuelto nunca vuelve a Programado; se resuelve con un desembolso nuevo que lo referencia (RD-14), o se cancela si la beca ya no está vigente.

## What Changes

- El Administrador financiero registra una falla (desembolso Programado → Fallido) con motivo y fecha; no cambia desembolsado ni comprometido.
- Registra una devolución (Pagado → Devuelto) con fecha, monto devuelto, motivo y referencia bancaria; el monto devuelto vuelve de desembolsado a comprometido (evento al Área 3) y el Becario es avisado para verificar sus datos de pago.
- Reprograma: crea un desembolso nuevo Programado, por el monto, que referencia al original; si la beca está Suspendida queda Detenido; si está Revocada o Concluida no se reprograma y se cancela el pendiente.
- Un Fallido o Devuelto nunca vuelve a Programado ni pasa a Pagado.
- Los Fallidos y Devueltos sin resolver aparecen en la bandeja "Desembolsos por resolver" y no cuentan como pagados.
- Se registran `DesembolsoFallido`, `DesembolsoDevuelto`, `DesembolsoReprogramado` y `DesembolsoCancelado`.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `desembolsos`: se agregan los requisitos de desembolsos fallidos, devueltos y su reprogramación.

## Impact

- **Trazabilidad:** RF-20 · HU-44 (CA-44.1 a CA-44.6, FA-1 a FA-5) · reglas RD-14, RN-18, RN-12, RN-03 · invariantes INV-CAL-07 a 09 y 13.
- **Microservicios:**
  - `Ascenso.Desembolsos`: métodos `RegistrarFalla`, `RegistrarDevolucion` y `Reprogramar`, bandeja "por resolver".
  - Programas y presupuesto (Área 3): **consume** `DesembolsoDevuelto` y `DesembolsoCancelado`.
  - Comunicaciones (Área 6): notifica al Becario con el motivo y la acción esperada.
- **Documentación de referencia:** `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md`, `10-eventos-de-dominio.md`, `11-casos-de-uso.md`, `13-trazabilidad-reglas.md`, `15-decisiones-y-supuestos.md`.