## ADDED Requirements

### Requirement: Costos de matrícula de referencia por periodo
La Dirección MUST poder registrar el costo de matrícula de referencia de una o varias carreras activas de una universidad con convenio Vigente para un periodo académico existente. Cada costo MUST ser mayor que cero y MUST NOT existir ya otro costo de esa carrera para ese periodo. El registro MUST ser todo o nada y MUST conservar los costos de los periodos anteriores. (HU-31 pasos 3–5, CA-31.1, FA-2, RD-10)

#### Scenario: CA-31.1 Nuevo periodo
- **GIVEN** una carrera con costo de 1.200 en 2026-2
- **WHEN** la Dirección registra 1.350 para 2027-1
- **THEN** ambos costos quedan en el historial de la carrera

#### Scenario: FA-2 Costo cero o negativo
- **GIVEN** una solicitud con un costo de 0 para una carrera
- **WHEN** la Dirección la registra
- **THEN** el sistema la rechaza, señala esa carrera y no registra ningún costo

#### Scenario: Costo ya registrado para el periodo
- **GIVEN** una carrera que ya tiene costo en 2027-1
- **WHEN** la Dirección registra otro costo de esa carrera para 2027-1
- **THEN** el sistema lo rechaza y señala la carrera

#### Scenario: Todo o nada
- **GIVEN** una solicitud con un costo válido y otro inválido
- **WHEN** la Dirección la registra
- **THEN** no se registra ninguno de los dos

#### Scenario: Universidad sin convenio Vigente
- **GIVEN** una universidad cuyo convenio está Vencido
- **WHEN** la Dirección registra costos
- **THEN** el sistema lo rechaza

#### Scenario: Carrera retirada o ajena
- **GIVEN** una carrera retirada o que no es de la universidad
- **WHEN** la Dirección registra su costo
- **THEN** el sistema lo rechaza y señala la carrera

#### Scenario: Periodo académico inexistente
- **GIVEN** un periodo académico que no existe
- **WHEN** la Dirección registra costos para ese periodo
- **THEN** el sistema lo rechaza

### Requirement: Corrección de un costo no usado
La Dirección MUST poder corregir un costo con justificación solo si todavía no se usó en ninguna oferta, renovación ni desembolso. Cada corrección MUST quedar en el historial del costo con el monto anterior, el nuevo, la justificación y quién la hizo. Un costo usado MUST NOT modificarse. (FA-1, CA-31.4, RD-10)

#### Scenario: FA-1 Corregir un costo no usado
- **GIVEN** un costo de 1.350 en 2027-1 que no se usó en ningún cálculo
- **WHEN** la Dirección lo corrige a 1.400 con la justificación "Error de transcripción"
- **THEN** el costo queda en 1.400 y su historial muestra la corrección de 1.350 a 1.400 con la justificación

#### Scenario: CA-31.4 Costo ya usado
- **GIVEN** un costo de 2026-2 usado en una oferta
- **WHEN** la Dirección intenta corregirlo
- **THEN** el sistema lo rechaza e informa que ese periodo ya tiene cálculos asociados

#### Scenario: Corrección sin justificación o al mismo monto
- **GIVEN** un costo no usado
- **WHEN** la Dirección lo corrige sin justificación o al mismo monto
- **THEN** el sistema lo rechaza

#### Scenario: Costo inexistente
- **GIVEN** una carrera sin costo para el periodo indicado
- **WHEN** la Dirección intenta corregirlo
- **THEN** el sistema responde que el costo no existe

### Requirement: Historial y costo de cada periodo
El sistema MUST mostrar, por carrera, el historial de costos por periodo con sus correcciones, y MUST ofrecer el costo de un periodo para calcular montos. Un costo nuevo MUST NOT cambiar el costo de los periodos anteriores. (HU-31 pasos 2 y 6, CA-31.2)

#### Scenario: Historial por carrera
- **GIVEN** una carrera con costos en 2026-2 y 2027-1, y una corrección en 2027-1
- **WHEN** la Dirección consulta los costos de la universidad
- **THEN** ve ambos periodos de la carrera y la corrección de 2027-1

#### Scenario: CA-31.2 Valor histórico intacto
- **GIVEN** un costo de 1.200 en 2026-2
- **WHEN** se registra el costo de 1.350 para 2027-1
- **THEN** el costo de 2026-2 sigue siendo 1.200 y el de 2027-1 es 1.350

#### Scenario: Periodo sin costo
- **GIVEN** una carrera sin costo para 2028-1
- **WHEN** se pide el costo de 2028-1
- **THEN** no hay costo para ese periodo

### Requirement: Costos administrados solo por la Dirección con verificación en dos pasos
Solo la Dirección con verificación en dos pasos MUST poder registrar y corregir costos. La consulta del historial MUST exigir Dirección o Coordinador con verificación en dos pasos. Cada registro y corrección MUST quedar en la bitácora y en el outbox en la misma transacción. (RN-03, RN-12)

#### Scenario: El Coordinador no registra costos
- **GIVEN** un usuario Coordinador con verificación en dos pasos
- **WHEN** intenta registrar costos
- **THEN** el sistema le niega el acceso

#### Scenario: Bitácora de la corrección
- **GIVEN** una corrección válida
- **WHEN** se confirma
- **THEN** la bitácora registra `CostoDeMatriculaCorregido` con el monto anterior, el nuevo y la justificación
