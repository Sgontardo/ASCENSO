## ADDED Requirements

### Requirement: Consistencia de cupo y alcance en la vista de presupuesto

El servicio MUST actualizar la vista y registrar la bitácora y el outbox en la transacción del programa cuando cambien sus cifras, estado o coordinador. La Dirección con 2FA MAY aumentar el cupo de un programa Vigente por la ruta de modificación.

#### Scenario: Aumento de cupo en un programa Vigente

- **GIVEN** un programa Vigente con cupo ocupado
- **WHEN** la Dirección con 2FA envía un aumento de cupo y mantiene los demás datos
- **THEN** aumentan el cupo total y el disponible y la bitácora registra los cupos anterior y nuevo

#### Scenario: Modificación no permitida en un programa Vigente

- **WHEN** la Dirección intenta reducir el cupo o cambiar otro dato del programa Vigente
- **THEN** la modificación se rechaza y la vista conserva las cifras anteriores

#### Scenario: Alta y reasignación visibles al confirmar

- **WHEN** se registra un programa o se cambia su coordinador
- **THEN** la vista refleja el alta o el nuevo responsable en la misma transacción
- **AND** el coordinador anterior pierde acceso al detalle del historial de ese programa

#### Scenario: Instalación sobre datos existentes

- **GIVEN** filas de presupuesto faltantes o desactualizadas
- **WHEN** se aplica la migración
- **THEN** la vista refleja las cifras, estado y coordinador actuales de cada programa
