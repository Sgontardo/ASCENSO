## ADDED Requirements

### Requirement: Declaración de conflicto previa al expediente
Antes de mostrarle el expediente y la rúbrica de una postulación asignada, el sistema MUST exigir al evaluador una declaración de conflicto de interés, con o sin conflicto. Hasta registrarla, el sistema MUST mostrarle solo el nombre del postulante, su universidad y su carrera, y MUST rechazar en el servidor cualquier pedido del expediente. (RN-02, HU-17 pasos 1 y 2, CA-17.1)

#### Scenario: CA-17.1 Declaración previa
- **GIVEN** una evaluación Asignada sin declaración
- **WHEN** el evaluador abre la postulación
- **THEN** ve el nombre del postulante, su universidad y su carrera
- **AND** no ve el expediente ni la rúbrica hasta registrar su declaración

#### Scenario: Pedido directo del expediente sin declaración
- **GIVEN** una evaluación Asignada sin declaración
- **WHEN** el evaluador pide el expediente directamente a la API
- **THEN** el servidor lo rechaza indicando que primero debe declarar el conflicto de interés

### Requirement: Declaración sin conflicto
Cuando el evaluador declara que no tiene conflicto de interés con el postulante, el sistema MUST registrar DeclaracionSinConflictoRegistrada con el evaluador, la postulación, la fecha y la hora, y MUST mostrarle el expediente y la rúbrica del ciclo. La declaración sin conflicto MUST registrarse una sola vez: repetirla MUST NOT cambiar su fecha ni registrar otro evento. (HU-17 pasos 3 a 5, CA-17.2, RD-57)

#### Scenario: CA-17.2 Sin conflicto
- **GIVEN** una evaluación Asignada sin declaración
- **WHEN** el evaluador declara "No tengo conflicto de interés con este postulante" y confirma
- **THEN** la bitácora registra DeclaracionSinConflictoRegistrada con el evaluador, la postulación, la fecha y la hora
- **AND** el evaluador ve el expediente y la rúbrica

#### Scenario: Declarar sin conflicto dos veces (RD-57)
- **GIVEN** una evaluación con la declaración sin conflicto ya registrada
- **WHEN** el evaluador vuelve a declarar sin conflicto
- **THEN** la declaración conserva su fecha original y no se registra otro DeclaracionSinConflictoRegistrada

### Requirement: Declaración con conflicto
Cuando el evaluador declara conflicto de interés, MUST indicar la causa (parentesco, relación académica, relación laboral, relación personal u otra) y una explicación no vacía para cualquier causa. Al registrarla, el sistema MUST anular la evaluación, retirarla de su bandeja, no mostrarle el expediente y registrar ConflictoDeInteresDeclarado con la causa y la explicación y EvaluacionAnulada. (RN-02, HU-17 FA-1, FA-3, CA-17.3, RD-59)

#### Scenario: CA-17.3 Con conflicto
- **GIVEN** una evaluación Asignada sin declaración
- **WHEN** el evaluador declara conflicto por parentesco con una explicación y confirma
- **THEN** la evaluación queda Anulada y la postulación sale de su bandeja
- **AND** se registran ConflictoDeInteresDeclarado y EvaluacionAnulada
- **AND** el Coordinador recibe la alerta de que la postulación requiere reasignación

#### Scenario: FA-3 Explicación vacía
- **GIVEN** una evaluación Asignada
- **WHEN** el evaluador declara conflicto por parentesco con la explicación "   "
- **THEN** no se registra nada, la evaluación sigue Asignada y se le pide la explicación

#### Scenario: Explicación obligatoria para cualquier causa (RD-59)
- **GIVEN** una evaluación Asignada
- **WHEN** el evaluador declara conflicto por relación laboral sin explicación
- **THEN** no se registra nada y se le pide la explicación

#### Scenario: Sin acceso al expediente tras declarar conflicto
- **GIVEN** una evaluación Anulada por conflicto
- **WHEN** el evaluador pide el expediente
- **THEN** el servidor lo rechaza

### Requirement: Conflicto descubierto después de abrir el expediente
Con el periodo de revisión abierto, el evaluador MUST poder declarar conflicto aunque su evaluación esté En borrador o Enviada, aunque antes haya declarado sin conflicto. Se aplica la declaración con conflicto y, si estaba Enviada, la evaluación Anulada MUST dejar de contar para el mínimo y el consolidado. (HU-17 FA-2, CA-17.4, RD-07)

#### Scenario: CA-17.4 Conflicto tras enviar
- **GIVEN** una evaluación Enviada con el periodo de revisión abierto
- **WHEN** el evaluador declara conflicto de interés
- **THEN** la evaluación queda Anulada
- **AND** deja de contar para el mínimo y el consolidado de la postulación

#### Scenario: Conflicto en borrador
- **GIVEN** una evaluación En borrador con la declaración sin conflicto registrada
- **WHEN** el evaluador declara conflicto de interés
- **THEN** la evaluación queda Anulada y se registra ConflictoDeInteresDeclarado

### Requirement: La declaración con conflicto es definitiva
Una evaluación Anulada MUST NOT admitir ninguna nueva declaración: el evaluador no puede volver a declarar sin conflicto ni repetir el conflicto, y la evaluación sigue Anulada. (RN-03, RD-58)

#### Scenario: Declarar sin conflicto después de un conflicto
- **GIVEN** una evaluación Anulada por conflicto
- **WHEN** el evaluador intenta declarar sin conflicto
- **THEN** el sistema lo rechaza y la evaluación sigue Anulada

#### Scenario: Declarar sobre una evaluación anulada por desactivación
- **GIVEN** una evaluación Anulada porque el miembro fue desactivado
- **WHEN** el evaluador intenta declarar
- **THEN** el sistema lo rechaza

### Requirement: Sin declaraciones con la revisión cerrada
Con el periodo de revisión del ciclo cerrado, el sistema MUST NOT registrar ninguna declaración, con o sin conflicto, y MUST sugerir al evaluador informar al Coordinador por mensajería. El vencimiento de la fecha límite de revisión, sin cierre del periodo, MUST NOT impedir declarar. (HU-17 FA-5, RD-62)

#### Scenario: FA-5 Periodo de revisión cerrado
- **GIVEN** una evaluación Asignada de un ciclo con el periodo de revisión cerrado
- **WHEN** el evaluador intenta declarar conflicto de interés
- **THEN** no se registra nada y se le sugiere informar al Coordinador por mensajería

#### Scenario: Fecha límite vencida con el periodo abierto (RD-62)
- **GIVEN** una evaluación Asignada cuya fecha límite de revisión ya pasó, con el periodo de revisión abierto
- **WHEN** el evaluador declara sin conflicto
- **THEN** la declaración se registra

### Requirement: Exclusión futura del miembro con conflicto
Un miembro que declaró conflicto con un postulante MUST quedar excluido como evaluador de cualquier otra postulación de ese postulante en el mismo ciclo. (RN-02, HU-17 CA-17.5, RD-52)

#### Scenario: CA-17.5 Exclusión futura
- **GIVEN** un miembro que declaró conflicto con un postulante en una postulación del ciclo
- **WHEN** el Coordinador asigna evaluadores a otra postulación de ese postulante en el ciclo
- **THEN** ese miembro no aparece como opción

### Requirement: Bandeja del evaluador
El Miembro del comité MUST ver en su bandeja sus evaluaciones no Anuladas de todos los programas en que integra el comité, con el nombre del postulante, la universidad, la carrera, el estado, si ya declaró y la fecha límite de revisión. (HU-17 paso 1, RD-60)

#### Scenario: Ver la bandeja
- **GIVEN** un evaluador con una evaluación Asignada en el programa A, otra en el programa B y una Anulada
- **WHEN** abre su bandeja
- **THEN** ve las dos evaluaciones no Anuladas con el nombre, la universidad y la carrera del postulante
- **AND** no ve la evaluación Anulada

### Requirement: Acceso del evaluador a su evaluación
Solo el evaluador asignado, con rol de Miembro del comité y sesión con verificación en dos pasos, MUST poder declarar sobre su evaluación y ver su expediente. El servidor MUST verificarlo a partir del token en cada operación. Para cualquier otro usuario, la evaluación MUST responderse como no encontrada, sin revelar que existe. (RF-37, RD-56)

#### Scenario: Evaluación de otro evaluador
- **GIVEN** una evaluación asignada a otro miembro del comité
- **WHEN** un evaluador intenta declarar sobre ella o ver su expediente
- **THEN** se informa que la evaluación no se encontró y nada cambia

#### Scenario: Sesión sin verificación en dos pasos
- **GIVEN** el evaluador asignado con una sesión sin verificación en dos pasos
- **WHEN** intenta declarar
- **THEN** se le niega el acceso

#### Scenario: Coordinador intenta declarar
- **GIVEN** un usuario con rol de Coordinador de programa
- **WHEN** intenta abrir la bandeja del evaluador o declarar
- **THEN** se le niega el acceso

### Requirement: Bitácora inmutable de las declaraciones
Los registros DeclaracionSinConflictoRegistrada, ConflictoDeInteresDeclarado, con la causa y la explicación, y EvaluacionAnulada MUST quedar en la bitácora en la misma transacción que la declaración, y MUST NOT poder editarse ni borrarse. Una declaración rechazada MUST NOT dejar registro. (RN-03, RF-35, CA-17.6)

#### Scenario: CA-17.6 Bitácora inmutable
- **GIVEN** una declaración registrada en la bitácora
- **WHEN** cualquier usuario intenta editarla o borrarla
- **THEN** no se permite y el registro se conserva

#### Scenario: Declaración rechazada no deja rastro
- **GIVEN** una declaración de conflicto con la explicación vacía
- **WHEN** termina la operación
- **THEN** no se registra ConflictoDeInteresDeclarado ni EvaluacionAnulada

### Requirement: Alerta de reasignación sin datos del conflicto
Al declarar conflicto, el Coordinador MUST recibir la alerta "postulación requiere reasignación por conflicto de interés", que MUST NOT incluir la causa ni la explicación; estas quedan solo en la bitácora. Una falla al notificar MUST NOT revertir la declaración. (HU-17 Notificación, RF-31, RD-61)

#### Scenario: Alerta sin la explicación (RD-61)
- **GIVEN** un evaluador que declara conflicto por parentesco con una explicación
- **WHEN** se publica la alerta al Coordinador
- **THEN** la alerta identifica la postulación y el motivo conflicto de interés, sin la causa ni la explicación
