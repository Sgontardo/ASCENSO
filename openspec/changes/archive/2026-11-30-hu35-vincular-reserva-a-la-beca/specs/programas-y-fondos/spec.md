## ADDED Requirements

### Requirement: Reserva vinculada a la beca al aceptar

Al aceptar una oferta, el servicio MUST asociar su reserva vigente a la beca dentro de la misma transacción. El identificador de la reserva y las cifras totales de presupuesto y cupo se conservan.

#### Scenario: Aceptación con reserva vigente

- **GIVEN** una oferta emitida con su reserva vigente
- **WHEN** el postulante titular acepta la oferta
- **THEN** la reserva queda identificada por la beca y la vista mueve su monto de ofertas emitidas a becas sin desembolsar
- **AND** el monto total comprometido, el disponible y el cupo ocupado conservan sus valores

#### Scenario: Oferta sin reserva vigente

- **WHEN** el postulante intenta aceptar una oferta cuya reserva se liberó o falta
- **THEN** el sistema responde 409 y no confirma la aceptación ni sus efectos

#### Scenario: Reservas de ofertas aceptadas previamente

- **WHEN** se aplica la migración sobre datos existentes
- **THEN** las reservas de ofertas aceptadas quedan vinculadas a su beca y la vista refleja el desglose corregido
