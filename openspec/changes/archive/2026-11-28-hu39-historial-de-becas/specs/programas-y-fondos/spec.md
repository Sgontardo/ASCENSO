## ADDED Requirements

### Requirement: Historial de postulaciones y becas
El sistema MUST permitir consultar el historial de postulaciones y becas por persona (identificación), por programa o por periodo académico, en orden cronológico, con el estado de cada una con el nombre del PRD, sus montos, su total desembolsado, su cumplimiento académico y su motivo de finalización, sin datos socioeconómicos. (HU-39 pasos 1–3, RF-18, FA-1, FA-3)

#### Scenario: CA-39.1 Por persona
- **GIVEN** una persona con una postulación Retirada en 2025-2 y una beca Activa en 2026-1
- **WHEN** se consulta por su identificación
- **THEN** aparecen ambas en orden cronológico con su estado y motivo

#### Scenario: CA-39.2 Por programa y por periodo
- **GIVEN** un programa con 12 becas en 2026-1
- **WHEN** se consulta por ese programa y ese periodo
- **THEN** aparecen las 12

#### Scenario: FA-1 Sin resultados
- **GIVEN** una identificación sin postulaciones ni becas
- **WHEN** se consulta
- **THEN** el resultado está vacío

#### Scenario: Desembolsos y devoluciones
- **GIVEN** una beca con dos desembolsos pagados y uno devuelto
- **WHEN** se consulta
- **THEN** el total desembolsado descuenta el devuelto

### Requirement: Beca vigente señalada
En la consulta por persona, el sistema MUST indicar si tiene hoy alguna beca vigente (Otorgada, Activa, Suspendida o Renovada) y si es de cobertura completa. (HU-39 paso 4, RN-01)

#### Scenario: CA-39.3 Beca vigente señalada
- **GIVEN** una persona con una beca de cobertura completa Suspendida
- **WHEN** se consulta
- **THEN** se indica que tiene una beca vigente de cobertura completa

### Requirement: Alcance del historial según el rol
El sistema MUST mostrar al Coordinador el detalle completo de sus programas y, de otros programas, solo programa, periodo, estado y cobertura; la Dirección y el Administrador financiero MUST ver el detalle completo; cualquier otro rol MUST recibir acceso denegado. (HU-39 FA-2, FA-4, RN-12)

#### Scenario: CA-39.4 Alcance
- **GIVEN** un Coordinador del programa A
- **WHEN** consulta una beca del programa B
- **THEN** no ve montos ni cumplimiento académico

#### Scenario: CA-39.5 Acceso denegado
- **GIVEN** un miembro del comité evaluador
- **WHEN** intenta consultar el historial
- **THEN** se le niega el acceso
