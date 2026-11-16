# Spec Delta: control-de-acceso

## Purpose

Entregar cada operación y cada dato solo a quien tiene la identidad, el permiso, el alcance y la ausencia de conflicto necesarios, verificándolo siempre en el servidor, para proteger la información de los postulantes y de los fondos (RF-37, RNF de confidencialidad; HU-77).

## ADDED Requirements

### Requirement: Verificación en el servidor en cada operación
En cada operación, el sistema MUST verificar en el servidor la sesión, el segundo factor si el tipo lo exige, el permiso del tipo de usuario para esa operación y el alcance sobre el programa del dato; si falta cualquiera, MUST rechazarla aunque la interfaz no muestre el botón. (RD-23, CA-77.2)

#### Scenario: Llamada directa sin permiso
- **GIVEN** un Miembro del comité
- **WHEN** llama directamente al servicio de confirmar desembolsos
- **THEN** el servidor rechaza la operación

#### Scenario: Sesión vencida
- **GIVEN** una sesión vencida
- **WHEN** el usuario intenta una operación
- **THEN** el sistema la rechaza y pide iniciar sesión

### Requirement: Solo datos propios para postulantes y becarios
Para Postulantes y Becarios, el sistema MUST verificar que el dato solicitado sea propio y MUST rechazar cualquier dato ajeno. (HU-77 FA-3, CA-77.1)

#### Scenario: Calendario de otra beca
- **GIVEN** un Becario
- **WHEN** pide por URL el calendario de desembolsos de otra beca
- **THEN** el servidor rechaza la solicitud
- **AND** la bitácora registra AccesoDenegado

### Requirement: Respuesta uniforme al denegar
Al denegar, el sistema MUST responder "No tiene permiso para esta operación" sin revelar si el dato existe, y MUST registrar AccesoDenegado cuando se trate de datos sensibles u operaciones restringidas. (HU-77 FA-2, CA-77.4)

#### Scenario: Inexistente y fuera de alcance
- **GIVEN** un identificador inexistente y otro de un programa fuera del alcance de un Coordinador
- **WHEN** el Coordinador los pide
- **THEN** recibe la misma respuesta en ambos casos

### Requirement: Datos socioeconómicos protegidos
El sistema MUST entregar los datos socioeconómicos y los documentos del expediente solo al propio postulante y a quien tenga el permiso de verlos, alcance en el programa y, si es evaluador, la postulación asignada. (RD-25, CA-77.3)

#### Scenario: Usuario de reportería
- **GIVEN** un usuario sin el permiso de ver datos socioeconómicos
- **WHEN** consulta una postulación de su alcance
- **THEN** no recibe ingreso familiar, composición familiar ni documentos del expediente

### Requirement: Puntuaciones de otros evaluadores
El sistema MUST entregar a un evaluador solo su propia evaluación de una postulación y MUST NOT entregarle las puntuaciones de otros evaluadores antes del cierre de la revisión. (RN-25, RF-37, CA-77.7)

#### Scenario: Evaluador consulta la postulación
- **GIVEN** un evaluador asignado a una postulación con otras dos evaluaciones Enviadas
- **WHEN** consulta la postulación o llama al servicio de evaluaciones antes del cierre de la revisión
- **THEN** solo recibe su propia evaluación

### Requirement: Finanzas no modifica rúbricas
El sistema MUST rechazar en el servidor cualquier intento de un Administrador financiero de crear o modificar una rúbrica. (RN-25, RF-37, CA-77.8)

#### Scenario: Intento por el servicio
- **GIVEN** un Administrador financiero
- **WHEN** intenta modificar una rúbrica por la interfaz o directamente por el servicio
- **THEN** el servidor lo rechaza

### Requirement: Conflicto de interés como fuera de alcance
Si el usuario tiene un conflicto de interés declarado con el postulante, el sistema MUST tratar su postulación, su beca y su expediente como fuera de su alcance. (RN-02, HU-77 FA-5, CA-77.6)

#### Scenario: Coordinador con conflicto
- **GIVEN** un Coordinador con conflicto declarado con un postulante de su programa
- **WHEN** abre la postulación de ese postulante
- **THEN** el sistema la rechaza

### Requirement: Alerta por intentos repetidos
Si un usuario acumula 10 accesos denegados en 10 minutos, el sistema MUST avisar a la Dirección. (HU-77 FA-4, CA-77.5)

#### Scenario: Diez rechazos
- **GIVEN** un usuario con 9 accesos denegados en los últimos 8 minutos
- **WHEN** recibe un décimo acceso denegado
- **THEN** la Dirección recibe un aviso con el usuario y la cantidad
