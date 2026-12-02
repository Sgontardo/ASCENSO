## ADDED Requirements

### Requirement: Inmutabilidad de matrícula frente a la emisión de ofertas

El servicio MUST usar las ofertas persistidas con cobertura total o parcial como evidencia de que se usó el costo de la universidad, carrera y periodo. La corrección MUST conservar la bitácora vigente y respetar el orden de confirmación cuando concurra con la emisión.

#### Scenario: Oferta emitida con costo de matrícula

- **GIVEN** una oferta emitida con cobertura total o parcial
- **WHEN** la Dirección intenta corregir el costo utilizado
- **THEN** la API responde 409 con `Costo.YaUsadoEnCalculos`

#### Scenario: Oferta de monto fijo o emisión sin confirmar

- **GIVEN** una oferta de monto fijo o un intento de emisión sin confirmar
- **WHEN** la Dirección corrige el costo con una justificación y el costo carece de otros usos
- **THEN** se registra la corrección con su historial y bitácora

#### Scenario: Corrección concurrente con emisión

- **GIVEN** una emisión que calcula con matrícula y una corrección sobre el mismo costo
- **WHEN** ambas operaciones coinciden
- **THEN** si la emisión confirma primero, la corrección se rechaza
- **AND** si la corrección confirma primero, la emisión usa el monto corregido
