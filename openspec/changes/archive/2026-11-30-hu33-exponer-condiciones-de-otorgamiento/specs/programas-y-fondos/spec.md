## ADDED Requirements

### Requirement: Condiciones de otorgamiento para el ranking

Programas MUST ofrecer una consulta JWT de integración que devuelve el menor cupo entre el ciclo y el disponible del programa, el presupuesto disponible y el monto del primer periodo para cada postulación solicitada (HU-20, HU-33, D-A3-07).

#### Scenario: Estimación con el presupuesto y el cupo vigentes

- **GIVEN** un programa Vigente con reservas y postulaciones en evaluación de su ciclo
- **WHEN** Evaluación solicita las condiciones de otorgamiento con un JWT de integración
- **THEN** Programas devuelve `cupoDelCiclo`, `presupuestoDisponible` y `montosEstimados` con `postulacionId` y `montoEstimado`
- **AND** calcula cada monto con la cobertura y, cuando corresponda, con el costo de matrícula de la carrera en el periodo del ciclo
- **AND** conserva las reservas y el uso de costos de matrícula

#### Scenario: Datos insuficientes para calcular el ranking

- **WHEN** una postulación solicitada no pertenece al catálogo en evaluación del ciclo o falta un costo necesario
- **THEN** Programas devuelve un error de negocio con la postulación afectada y sin montos parciales
