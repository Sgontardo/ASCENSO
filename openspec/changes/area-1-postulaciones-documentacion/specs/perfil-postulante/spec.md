## Purpose

Registrar y mantener el perfil personal, académico y socioeconómico del postulante, requisito para postular a los programas de beca de la Fundación.

## ADDED Requirements

### Requirement: HU-01 Registrar el perfil de postulante
El sistema MUST registrar el perfil de un postulante solo con los campos mínimos completos, una universidad aliada con convenio vigente y una carrera elegible de ese convenio.

#### Scenario: CA-01.1 Registro válido
- **GIVEN** un postulante con cuenta verificada
- **WHEN** guarda su perfil con todos los campos mínimos, una universidad aliada con convenio vigente y una carrera elegible de ese convenio
- **THEN** el perfil queda registrado y puede iniciar una postulación

#### Scenario: CA-01.2 Campo mínimo faltante
- **GIVEN** un perfil sin ingreso familiar declarado
- **WHEN** el postulante guarda
- **THEN** el perfil no se registra y el campo se señala como obligatorio

#### Scenario: CA-01.3 Solo universidades y carreras elegibles
- **GIVEN** una universidad con convenio vencido y una carrera fuera del convenio
- **WHEN** el postulante abre la lista de universidades y la lista de carreras
- **THEN** esa universidad no aparece
- **AND** esa carrera no aparece

#### Scenario: CA-01.4 Identificación única
- **GIVEN** un perfil existente con la identificación V-12345678
- **WHEN** otro postulante intenta registrar esa misma identificación
- **THEN** el registro se rechaza sin mostrar los datos del perfil existente

#### Scenario: CA-01.5 Confidencialidad
- **GIVEN** un perfil registrado
- **WHEN** un usuario sin función de evaluación o decisión sobre sus postulaciones consulta el perfil
- **THEN** no ve el ingreso familiar ni la composición familiar

#### Scenario: CA-01.6 Copia al enviar
- **GIVEN** una postulación Recibida
- **WHEN** el postulante cambia su carrera en el perfil
- **THEN** la postulación conserva la carrera con que se envió
