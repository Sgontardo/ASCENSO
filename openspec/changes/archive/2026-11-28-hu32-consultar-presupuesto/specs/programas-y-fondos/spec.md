## ADDED Requirements

### Requirement: Cifras del presupuesto y del cupo por programa
El sistema MUST mostrar por programa el presupuesto total, el comprometido (ofertas emitidas, becas sin desembolsar y renovaciones pendientes), el desembolsado, el disponible (total − comprometido − desembolsado), el cupo y el cupo disponible (cupo − ofertas emitidas − becas vigentes que lo ocupan), con la fecha y hora del último cálculo. (HU-32 pasos 2 y 4, RF-12)

#### Scenario: CA-32.1 Cálculo
- **GIVEN** un programa con total 50.000, ofertas emitidas por 4.000, becas sin desembolsar por 10.000, renovaciones pendientes por 6.000 y desembolsado 12.000
- **WHEN** se consulta
- **THEN** el comprometido es 20.000 y el disponible 18.000

#### Scenario: CA-32.2 Cupo
- **GIVEN** un cupo de 10 con 2 ofertas emitidas y 6 becas vigentes
- **WHEN** se consulta
- **THEN** el cupo disponible es 2

#### Scenario: CA-32.3 Renovaciones cuentan
- **GIVEN** una solicitud de renovación pendiente de 3.000
- **WHEN** se consulta el programa
- **THEN** el disponible baja 3.000 antes de que se apruebe

#### Scenario: FA-2 Disponible en cero
- **GIVEN** un programa sin presupuesto disponible
- **WHEN** se lista
- **THEN** se marca como "sin presupuesto disponible"

### Requirement: Programas visibles según el rol
La Dirección y el Administrador financiero MUST ver todos los programas; el Coordinador MUST ver solo los programas de los que es responsable y MUST NOT acceder al detalle de otro programa. Todos MUST haber iniciado sesión con verificación en dos pasos. (HU-32 precondiciones, CA-32.5, FA-1, FA-3, RN-12)

#### Scenario: CA-32.5 Alcance
- **GIVEN** un Coordinador responsable de un programa y otros programas de otros coordinadores
- **WHEN** consulta la lista
- **THEN** solo ve los programas de los que es responsable

#### Scenario: FA-1 Sin programas
- **GIVEN** un Coordinador sin programas
- **WHEN** consulta la lista
- **THEN** la lista está vacía

#### Scenario: FA-3 Coordinador de otro programa
- **GIVEN** un Coordinador que no es responsable de un programa
- **WHEN** pide su detalle
- **THEN** el sistema le niega el acceso

#### Scenario: Detalle con aportes por donante
- **GIVEN** un programa con aportes de dos donantes y un ajuste
- **WHEN** el Administrador financiero pide el detalle
- **THEN** ve el desglose del comprometido y el neto aportado por cada donante

### Requirement: Cifras actualizadas sin recargar
Cada evento que cambia las cifras de un programa (aporte, ajuste, reserva, liberación, registro, aprobación) MUST actualizar el modelo de consulta en la misma transacción y MUST publicar PresupuestoDelProgramaActualizado con las cifras nuevas para que las pantallas abiertas se actualicen sin recargar. (HU-32 paso 5, CA-32.4)

#### Scenario: CA-32.4 Actualización en vivo
- **GIVEN** la pantalla de un programa abierta
- **WHEN** se reserva una oferta de 1.000 en ese programa
- **THEN** se publica PresupuestoDelProgramaActualizado con el disponible 1.000 menor
- **AND** la consulta muestra el disponible nuevo
