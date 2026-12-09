## ADDED Requirements

### Requirement: Entrega autenticada del vencimiento de oferta a Evaluación

Cuando el destino autenticado de Evaluación esté configurado, el despachador de Programas SHALL entregar `OfertaExpirada` con el JWT del cliente de servicio de Evaluación y preservar `eventoId`, `cicloId` y `montoLiberado`, incluido cero.

#### Scenario: Vencimiento con reserva vigente

- **WHEN** el trabajo programado expira una oferta y libera 1.200 del ciclo
- **THEN** el outbox entrega automáticamente a Evaluación un `OfertaExpirada` autenticado con `montoLiberado` de 1.200, y Evaluación propone a la primera postulación elegible dentro del monto

#### Scenario: Vencimiento tras liberar la reserva

- **WHEN** el trabajo programado expira una oferta cuya reserva ya fue liberada
- **THEN** el outbox entrega automáticamente a Evaluación un `OfertaExpirada` autenticado con `montoLiberado` cero y la lista de espera conserva su estado
