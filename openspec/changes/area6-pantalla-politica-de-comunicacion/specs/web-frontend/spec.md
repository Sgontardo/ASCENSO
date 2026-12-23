## ADDED Requirements

### Requirement: Configuración de recordatorios y avisos en el portal
El portal MUST ofrecer al Coordinador del programa y a la Dirección, en `/comunicaciones/recordatorios`, la consulta y el cambio de los días de antelación de los recordatorios, las horas de aviso al comité y los días hábiles sin respuesta de las consultas de un programa, indicando cuándo rige cada cambio. (HU-63 FA-2, HU-64 FA-4, HU-66 FA-1)

#### Scenario: Cambio de antelaciones
- **GIVEN** el Coordinador de un programa en la pantalla
- **WHEN** guarda los días 10 y 2
- **THEN** el portal confirma que rigen desde mañana y muestra las antelaciones de hoy sin cambio

#### Scenario: Valor fuera de rango
- **GIVEN** la Dirección en la pantalla
- **WHEN** escribe 800 horas de aviso al comité
- **THEN** el portal explica el rango permitido y no envía el cambio

#### Scenario: Programa fuera del alcance
- **GIVEN** un Coordinador que no cubre el programa elegido
- **WHEN** se carga la política
- **THEN** ve que no tiene permiso y no puede cambiar nada
