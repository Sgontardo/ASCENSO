## ADDED Requirements

### Requirement: Búsqueda en la bitácora
El sistema MUST permitir buscar en la bitácora por postulación o beca, persona, actor, tipo de acción, programa y rango de fechas, mostrando los registros completos (fecha y hora, actor y rol, acción, entidad, estado anterior y nuevo, justificación) en orden cronológico y en solo lectura. (RF-35, HU-71 pasos 1 a 4, CA-71.1 a CA-71.3)

#### Scenario: CA-71.1 Historia de una beca
- **GIVEN** una beca con otorgamiento, dos desembolsos y una suspensión
- **WHEN** la Dirección filtra la bitácora por esa beca
- **THEN** ve esos cuatro registros en orden con actor, fecha y justificación

#### Scenario: CA-71.2 Por actor
- **GIVEN** la bitácora con decisiones de varios usuarios
- **WHEN** la Dirección filtra por un Coordinador
- **THEN** ve solo las decisiones de ese Coordinador

#### Scenario: CA-71.3 Sin opciones de edición
- **GIVEN** la vista de la bitácora
- **WHEN** la Dirección abre un registro
- **THEN** no existe ninguna acción de edición ni de borrado

#### Scenario: Por rango de fechas y acción
- **GIVEN** registros de BecaSuspendida en marzo y abril de 2027
- **WHEN** la Dirección filtra por la acción BecaSuspendida y el rango del 2027-03-01 al 2027-03-31
- **THEN** ve solo las suspensiones de marzo

### Requirement: Sin resultados en la bitácora
Si ningún registro coincide con los filtros, el sistema MUST informarlo y conservar los filtros. (HU-71 FA-1)

#### Scenario: FA-1 Sin resultados
- **GIVEN** filtros sin registros que coincidan
- **WHEN** la Dirección busca
- **THEN** el sistema informa que no hay resultados y conserva los filtros

### Requirement: Alcance de la consulta de la bitácora
La Dirección MUST ver toda la bitácora; un Coordinador MUST ver solo los registros de sus programas; Administrador financiero, Miembro del comité, Postulante y Becario MUST recibir acceso denegado. La consulta MUST exigir una sesión verificada en dos pasos. (RN-12, HU-71 FA-2, FA-3, CA-71.4, CA-71.5)

#### Scenario: CA-71.4 Coordinador del programa A
- **GIVEN** un Coordinador responsable solo del programa A
- **WHEN** consulta la bitácora
- **THEN** no ve registros del programa B

#### Scenario: CA-71.5 Administrador financiero
- **GIVEN** un Administrador financiero
- **WHEN** intenta abrir la bitácora
- **THEN** el sistema le niega el acceso

#### Scenario: FA-3 Becario
- **GIVEN** un becario
- **WHEN** llama directamente al servicio de consulta de la bitácora
- **THEN** el servidor le niega el acceso

### Requirement: Exportar la bitácora
El sistema MUST permitir exportar el resultado de una búsqueda en CSV o PDF y MUST registrar cada exportación como BitacoraExportada con quién, cuándo y con qué filtros. (HU-71 paso 5)

#### Scenario: Exportación en CSV
- **GIVEN** una búsqueda por programa y rango de fechas
- **WHEN** la Dirección exporta en CSV
- **THEN** recibe el archivo con los registros del resultado
- **AND** la bitácora registra BitacoraExportada con sus filtros
