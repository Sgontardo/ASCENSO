# Proposal: HU-43 Confirmar un desembolso pagado con código de un solo uso

## Why

El presupuesto del programa debe reflejar el pago real (RF-20), y confirmar que un desembolso se pagó mueve dinero, así que por política del cliente exige un código de un solo uso (RN-11). Además, un pago nunca debe confirmarse sobre una beca suspendida o revocada (RD-13), aunque cambie mientras el Administrador ingresa el código.

## What Changes

- El Administrador financiero abre la lista de desembolsos Programados, elige uno y registra fecha de pago, monto pagado, método, referencia y destinatario.
- El sistema valida los datos (completos, fecha no futura, monto no mayor al programado), comprueba el estado de la beca, envía un código y, con el código válido, cambia el desembolso a Pagado.
- Pago parcial: si el monto pagado es menor, la diferencia queda como un desembolso nuevo Programado con la misma fecha.
- Un pago solo se confirma si la beca está Activa o Renovada en ese instante; si la beca se suspende o revoca, el pago se rechaza.
- Dos confirmaciones simultáneas del mismo desembolso producen un solo efecto.
- Se publica `DesembolsoPagado` para que el Área 3 traslade el monto de comprometido a desembolsado, y se notifica al Becario "Desembolso realizado".
- Los desembolsos se pagan contra los datos de pago vigentes al confirmar (CA-41.6).
- Se registran en la bitácora `CodigoDeVerificacionEnviado`, `VerificacionFallida` y `DesembolsoPagado`.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `desembolsos`: se agregan los requisitos de confirmación de desembolsos con código de un solo uso.

## Impact

- **Trazabilidad:** RF-20 · HU-43 (CA-43.1 a CA-43.7, FA-1 a FA-7) y CA-41.6 · reglas RN-04, RN-11, RN-18, RD-13, RN-03 · invariantes INV-CAL-04 a 06 · RNF de consistencia bajo concurrencia.
- **Microservicios:**
  - `Ascenso.Desembolsos`: método `ConfirmarPago` del agregado `CalendarioDeDesembolsos`, API de confirmación, consulta de estado de la beca y detección de pagos posteriores a un cambio de estado.
  - Seguimiento (Área 5): se **consulta** el estado de la beca de forma síncrona antes de confirmar.
  - Programas y presupuesto (Área 3): **consume** `DesembolsoPagado` para trasladar el monto de comprometido a desembolsado.
  - OTP de operaciones sensibles (dueño definitivo y contrato por acordar con el Área 7, ver `area-7/19` §3). Comunicaciones (Área 6): notificación al Becario al consumir `DesembolsoPagado`.
- **Documentación de referencia:** `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md`, `08-value-objects.md`, `10-eventos-de-dominio.md`, `11-casos-de-uso.md`, `12-consistencia-y-concurrencia.md`, `13-trazabilidad-reglas.md`.