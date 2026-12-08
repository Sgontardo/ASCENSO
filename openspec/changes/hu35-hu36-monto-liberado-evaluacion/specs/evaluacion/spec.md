## ADDED Requirements

### Requirement: Avance de lista de espera por liberación efectiva de una oferta

Evaluación MUST procesar `OfertaRechazada` u `OfertaExpirada` con un importe positivo conforme a HU-24 y su idempotencia por `eventoId`. Un importe de cero en esos eventos MUST reconocerse sin avanzar la lista de espera. (RF-10, HU-24 CA-24.3 y CA-24.4, RD-106)

#### Scenario: La oferta se cierra sin liberar cupo

- **GIVEN** una lista de espera vigente
- **WHEN** Evaluación recibe un rechazo o una expiración con `montoLiberado` de cero
- **THEN** confirma la recepción sin proponer otro candidato
