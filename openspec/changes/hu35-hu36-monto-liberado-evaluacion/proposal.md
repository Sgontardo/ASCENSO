## Why

Evaluación exige `cicloId` y `montoLiberado` para procesar `OfertaRechazada` y `OfertaExpirada`, pero Programas solo publica `cicloId`. Esto impide avanzar la lista de espera aunque la reserva se haya liberado.

## What Changes

- En HU-35 y HU-36 (RF-15 y RF-16), publicar el importe realmente liberado con el evento de rechazo o expiración de la oferta.
- En HU-24 (RF-10), reconocer una oferta cerrada sin una nueva liberación como un evento que no avanza la lista de espera.

## Capabilities

### Modified Capabilities

- `programas-y-fondos`
- `evaluacion`

## Impact

Programas conserva Otorgamiento, la reserva y su transacción local. Evaluación consume el importe en el endpoint de integración existente. El contrato de `BecaRevocada` conserva su tratamiento actual.
