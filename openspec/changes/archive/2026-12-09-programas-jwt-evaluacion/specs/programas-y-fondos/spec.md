## ADDED Requirements

### Requirement: Entrega autenticada de rechazos a Evaluación

Con el destino dedicado configurado, Programas MUST entregar `OfertaRechazada` a Evaluación desde su outbox usando un JWT de servicio de Keycloak. MUST conservar el `eventoId`, `cicloId` y `montoLiberado` del rechazo, incluso cuando el monto es cero. (HU-35, RF-16 y HU-24, RF-10)

#### Scenario: La oferta libera su reserva

- **WHEN** se rechaza una oferta y se liberan 1.200
- **THEN** el trabajo recurrente entrega el evento autenticado y Evaluación propone al primer candidato que cabe en ese importe

#### Scenario: La reserva ya estaba liberada

- **WHEN** se rechaza una oferta cuya reserva ya fue liberada
- **THEN** el trabajo recurrente entrega el evento autenticado con monto cero y Evaluación conserva la lista
