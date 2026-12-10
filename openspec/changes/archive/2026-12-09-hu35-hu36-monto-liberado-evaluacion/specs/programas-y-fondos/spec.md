## ADDED Requirements

### Requirement: Monto liberado al cerrar una oferta

Programas MUST publicar `cicloId` y `montoLiberado` en `OfertaRechazada` y `OfertaExpirada`. El monto MUST ser el que realmente libera esa operación. El cierre, la bitácora, el outbox y la liberación que corresponda MUST confirmarse en la misma transacción. (HU-35 CA-35.3, HU-36 CA-36.1 y CA-36.4, RF-15, RF-16)

#### Scenario: Rechazo de oferta con reserva vigente

- **GIVEN** una oferta Emitida con reserva vigente
- **WHEN** el postulante titular la rechaza dentro del plazo
- **THEN** `OfertaRechazada` contiene el ciclo de la oferta y el importe de su liberación

#### Scenario: Vencimiento de oferta con reserva vigente

- **GIVEN** una oferta que sigue Emitida con plazo vencido y reserva vigente
- **WHEN** el proceso programado la expira y vuelve a ejecutarse
- **THEN** se registra un único `OfertaExpirada` con el ciclo y el importe liberado

#### Scenario: Cierre sin nueva liberación

- **WHEN** se cierra una oferta cuya reserva falta o ya está liberada
- **THEN** el evento de cierre informa un `montoLiberado` de cero
