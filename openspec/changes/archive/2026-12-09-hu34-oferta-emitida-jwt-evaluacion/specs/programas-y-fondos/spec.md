## ADDED Requirements

### Requirement: Entrega autenticada de la emisión de oferta a Evaluación

Con el destino autenticado de Evaluación habilitado, Programas SHALL entregar automáticamente `OfertaEmitida` desde su outbox con el JWT del cliente de Evaluación, conservando `eventoId`, `ofertaId`, `cicloId` y `postulacionId`. El envío a Postulaciones SHALL conservar su configuración y sus credenciales.

#### Scenario: Emisión de una oferta de reemplazo

- **WHEN** el Coordinador emite una oferta para una postulación en estado `Propuesta` en la lista de espera
- **THEN** Evaluación recibe `OfertaEmitida` y retira la postulación de las pendientes al pasarla a `Llamada`, preservando las demás entradas

#### Scenario: Envío a dos destinatarios autenticados

- **WHEN** Evaluación y Postulaciones están configurados como destinos
- **THEN** ambos reciben el mismo `eventoId` mediante el JWT de su cliente y Evaluación recibe una sola entrega por intento
