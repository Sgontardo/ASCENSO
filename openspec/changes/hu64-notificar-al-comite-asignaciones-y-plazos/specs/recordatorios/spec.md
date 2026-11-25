## ADDED Requirements

### Requirement: Recordatorios al comité con pendientes
El sistema MUST recordar a cada evaluador, con la antelación del comité de su programa (por defecto 72 y 24 horas antes del cierre de la revisión), solo si tiene evaluaciones Asignadas o En borrador, indicando la cantidad pendiente. Cada recordatorio MUST registrarse como RecordatorioAlComiteEnviado. (RF-31, HU-64 pasos 2 y 4, CA-64.2)

#### Scenario: CA-64.2 Pendientes a 72 horas
- **GIVEN** una evaluadora con 3 evaluaciones En borrador a 72 horas del cierre
- **WHEN** corre el proceso de recordatorios
- **THEN** recibe un recordatorio con la cantidad 3
- **AND** se registra RecordatorioAlComiteEnviado

#### Scenario: Pendientes que bajan antes del recordatorio
- **GIVEN** un evaluador con 4 evaluaciones Asignadas
- **WHEN** envía 3 de ellas antes del recordatorio de 72 horas
- **THEN** el recordatorio indica la cantidad 1

### Requirement: Sin recordatorios al comité sin pendientes
El sistema MUST NOT enviar recordatorios a un evaluador que ya envió todas sus evaluaciones del ciclo. (RD-21, HU-64 FA-1, CA-64.3)

#### Scenario: CA-64.3 Sin pendientes
- **GIVEN** un evaluador con todas sus evaluaciones Enviadas
- **WHEN** faltan 72 o 24 horas para el cierre
- **THEN** no recibe recordatorios

#### Scenario: Evaluador desactivado
- **GIVEN** un evaluador con 2 evaluaciones Asignadas
- **WHEN** la Dirección lo desactiva y sus evaluaciones se anulan
- **THEN** no recibe recordatorios de ese ciclo

### Requirement: Urgencia a 24 horas
El recordatorio de la última antelación (por defecto 24 horas) MUST marcarse como urgente y MUST enviar una copia informativa al Coordinador del programa. (HU-64 paso 3, CA-64.4)

#### Scenario: CA-64.4 Urgencia a 24 horas
- **GIVEN** un evaluador con 1 evaluación Asignada a 24 horas del cierre
- **WHEN** corre el proceso de recordatorios
- **THEN** recibe un recordatorio de urgencia
- **AND** el Coordinador del programa recibe una copia informativa

### Requirement: Fecha límite propia de una evaluación adicional
Una evaluación adicional solicitada por discrepancia MUST usar su propia fecha límite para el aviso y para calcular sus recordatorios. (HU-64 FA-3)

#### Scenario: FA-3 Evaluación adicional por discrepancia
- **GIVEN** una evaluación adicional solicitada con fecha límite propia 2026-12-02
- **WHEN** se calculan su aviso y sus recordatorios
- **THEN** el aviso indica 2026-12-02
- **AND** las horas de antelación se cuentan respecto de 2026-12-02

### Requirement: Antelación del comité configurable
El sistema MUST permitir al Coordinador responsable del programa, o a la Dirección, cambiar las horas de antelación del comité del programa con valores positivos y sin repetidos. (HU-64 FA-4)

#### Scenario: FA-4 Cambio de horas de antelación
- **GIVEN** un programa con antelación del comité de 72 y 24 horas
- **WHEN** el Coordinador responsable la cambia a 48 y 12 horas
- **THEN** los recordatorios siguientes al comité de ese programa se envían a 48 y 12 horas del cierre

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador responsable solo del programa A
- **WHEN** intenta cambiar la antelación del comité del programa B
- **THEN** el sistema le niega el acceso
