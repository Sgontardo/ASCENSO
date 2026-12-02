## ADDED Requirements

### Requirement: Verificación de beca y obligación de compromiso

El servicio MUST comprobar la oferta aceptada de la beca antes de informar que satisface el requisito de compromiso para desembolsos.

#### Scenario: Beca desconocida

- **WHEN** se consulta un identificador sin oferta aceptada en Programas
- **THEN** la API responde 404

#### Scenario: Compromiso obligatorio ausente

- **GIVEN** la oferta aceptada exige compromiso y falta su registro
- **WHEN** se consulta la habilitación
- **THEN** la respuesta informa que el requisito impide desembolsar

#### Scenario: Beca exenta confirmada

- **GIVEN** la oferta aceptada quedó exenta de compromiso
- **WHEN** se consulta la habilitación
- **THEN** la respuesta informa que el requisito de compromiso se satisface
