## ADDED Requirements

### Requirement: Universidad de la oferta aceptada para Gestión de la Beca

Para HU-35 (RF-16), el servicio Programas MUST incluir en el evento de integración `OfertaAceptada` el `universidadId` de la oferta aceptada, sea obligatorio o no el compromiso. El `becaId` del evento MUST coincidir con el de la aceptación. La aceptación y el registro del evento en el outbox MUST confirmarse en la misma transacción.

#### Scenario: CA-35.1 Oferta exenta de compromiso

- **GIVEN** una oferta Emitida cuya universidad está registrada en la oferta y cuyo programa no exige compromiso
- **WHEN** el postulante titular acepta la oferta
- **THEN** `OfertaAceptada` contiene `universidadId`, el `becaId` de la aceptación y `exigeCompromiso` en `false`

#### Scenario: CA-35.2 Oferta con compromiso obligatorio

- **GIVEN** una oferta Emitida cuya universidad está registrada en la oferta y cuyo programa exige compromiso
- **WHEN** el postulante titular acepta la oferta
- **THEN** `OfertaAceptada` contiene `universidadId`, el `becaId` de la aceptación y `exigeCompromiso` en `true`
- **AND** el compromiso queda `Pendiente` para esa misma beca
