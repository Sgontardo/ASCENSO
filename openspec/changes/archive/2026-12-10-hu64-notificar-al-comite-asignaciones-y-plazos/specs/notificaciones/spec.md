## ADDED Requirements

### Requirement: Aviso de asignaciones al comité
Al registrarse una o varias asignaciones de evaluadores, el sistema MUST enviar a cada evaluador un único aviso por lote con el programa, el ciclo, la cantidad de postulaciones asignadas, la fecha límite de revisión y el enlace a su bandeja. El aviso MUST NOT incluir datos socioeconómicos ni nombres de postulantes. (RF-31, HU-64 paso 1, CA-64.1)

#### Scenario: CA-64.1 Ocho asignaciones en un lote
- **GIVEN** un ciclo con fecha límite de revisión 2026-11-30
- **WHEN** el Coordinador asigna 8 postulaciones a la evaluadora Marta en un mismo lote
- **THEN** Marta recibe un solo correo con la cantidad 8 y la fecha límite 2026-11-30
- **AND** el correo no contiene datos socioeconómicos ni nombres de postulantes

#### Scenario: Un lote con varios evaluadores
- **GIVEN** un lote que asigna 5 postulaciones a Marta y 3 a Luis
- **WHEN** se registran las asignaciones
- **THEN** Marta recibe un aviso con la cantidad 5 y Luis otro con la cantidad 3

### Requirement: Aviso al evaluador sustituto
Cuando una postulación se reasigna a un evaluador sustituto, el sistema MUST enviarle su propio aviso con la fecha límite de revisión. (HU-64 FA-2)

#### Scenario: FA-2 Evaluador sustituto
- **GIVEN** una postulación reasignada por conflicto de interés
- **WHEN** se asigna al evaluador sustituto
- **THEN** el sustituto recibe su propio aviso con la fecha límite de revisión
