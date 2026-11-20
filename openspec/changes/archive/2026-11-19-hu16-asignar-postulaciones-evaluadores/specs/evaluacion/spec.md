## ADDED Requirements

### Requirement: Asignar evaluadores a las postulaciones En evaluación
El Coordinador responsable MUST poder asignar una o varias postulaciones En evaluación de un ciclo de su programa a miembros del comité. Por cada par postulación–evaluador, el sistema MUST crear una evaluación Asignada, MUST registrar EvaluadorAsignado y MUST notificar al evaluador la postulación asignada y la fecha límite de revisión. (RF-06, HU-16 pasos 4, 7 y 9)

#### Scenario: CA-16.1 Asignación válida
- **GIVEN** una postulación En evaluación sin evaluaciones y un comité con dos miembros activos sin conflicto
- **WHEN** el Coordinador asigna la postulación a esos dos miembros
- **THEN** se crean dos evaluaciones Asignadas, una por cada evaluador
- **AND** se registra EvaluadorAsignado por cada una
- **AND** ambos evaluadores son notificados con la postulación y la fecha límite de revisión

#### Scenario: Varias postulaciones a la vez
- **GIVEN** dos postulaciones En evaluación del ciclo
- **WHEN** el Coordinador asigna ambas a los mismos dos evaluadores
- **THEN** cada postulación queda con dos evaluaciones Asignadas

### Requirement: Mínimo de dos evaluaciones válidas por postulación
Cada postulación asignada MUST quedar con al menos dos evaluaciones válidas, contando las que ya tenía y sin contar las Anuladas. Si quedaría con una sola y no hay excepción autorizada, el sistema MUST NOT asignar y MUST informar "Debe justificar la excepción de evaluador único". Seleccionar una postulación sin elegir ningún evaluador MUST rechazarse. (RN-07, RD-07, HU-16 paso 6)

#### Scenario: CA-16.2 Mínimo de dos
- **GIVEN** una postulación sin evaluaciones
- **WHEN** el Coordinador selecciona un solo evaluador, sin justificación, y confirma
- **THEN** no se asigna
- **AND** se informa "Debe justificar la excepción de evaluador único"

#### Scenario: Completar el mínimo con una evaluación existente
- **GIVEN** una postulación con una evaluación Asignada y una Anulada
- **WHEN** el Coordinador le asigna un evaluador más
- **THEN** la postulación queda con dos evaluaciones válidas, sin pedir justificación

#### Scenario: Postulación sin evaluadores elegidos
- **GIVEN** una postulación seleccionada para asignar
- **WHEN** el Coordinador confirma sin elegir ningún evaluador para ella
- **THEN** no se asigna y se informa que debe elegir al menos un evaluador

### Requirement: Excepción de evaluador único justificada
Si una postulación quedaría con una sola evaluación válida, el Coordinador MUST poder autorizar la excepción de evaluador único con una justificación no vacía. El sistema MUST asignar, MUST registrar ExcepcionDeEvaluadorUnicoAutorizada con la justificación y, desde entonces, el mínimo de esa postulación en el ciclo MUST ser uno. Una justificación vacía o de solo espacios MUST rechazarse. (RN-07, RN-03, HU-16 FA-1, FA-2, RD-53)

#### Scenario: CA-16.3 Excepción justificada
- **GIVEN** una postulación sin evaluaciones
- **WHEN** el Coordinador selecciona un evaluador con la justificación "Comité reducido por licencia de un miembro" y confirma
- **THEN** se crea una evaluación Asignada
- **AND** la bitácora registra ExcepcionDeEvaluadorUnicoAutorizada con esa justificación

#### Scenario: FA-2 Justificación vacía
- **GIVEN** una postulación que quedaría con una sola evaluación
- **WHEN** el Coordinador confirma con la justificación "   "
- **THEN** no se asigna y se informa "Debe justificar la excepción de evaluador único"

#### Scenario: Excepción ya autorizada
- **GIVEN** una postulación con la excepción de evaluador único autorizada, cuya única evaluación fue Anulada
- **WHEN** el Coordinador le asigna un evaluador sustituto sin justificación
- **THEN** se asigna y no se registra otra ExcepcionDeEvaluadorUnicoAutorizada

#### Scenario: Justificación innecesaria
- **GIVEN** una postulación sin evaluaciones
- **WHEN** el Coordinador le asigna dos evaluadores y escribe además una justificación
- **THEN** se asigna sin registrar ExcepcionDeEvaluadorUnicoAutorizada

### Requirement: Solo evaluadores activos y sin conflicto
Para cada postulación, el sistema MUST ofrecer solo miembros activos del comité del programa sin conflicto declarado con el postulante en el mismo ciclo. Si se envía a la API un evaluador que no es miembro activo o que tiene conflicto, el servidor MUST rechazar la asignación. (RN-02, HU-16 paso 5, RD-51, RD-52)

#### Scenario: CA-16.4 Conflicto excluido
- **GIVEN** un miembro activo que declaró conflicto con el postulante en otra postulación del mismo ciclo
- **WHEN** el Coordinador consulta los evaluadores disponibles para una postulación de ese postulante
- **THEN** ese miembro no aparece como opción

#### Scenario: Miembro inactivo excluido
- **GIVEN** un miembro inactivo del comité
- **WHEN** el Coordinador consulta los evaluadores disponibles
- **THEN** ese miembro no aparece como opción

#### Scenario: Evaluador con conflicto enviado a la API
- **GIVEN** un miembro con conflicto declarado con el postulante en el ciclo
- **WHEN** se envía directamente a la API la asignación de esa postulación a ese miembro
- **THEN** el servidor la rechaza indicando el evaluador no disponible y no se crea ninguna evaluación

#### Scenario: Conflicto de otro ciclo
- **GIVEN** un miembro que declaró conflicto con el postulante en un ciclo anterior
- **WHEN** el Coordinador consulta los evaluadores disponibles en el ciclo actual
- **THEN** ese miembro aparece como opción

### Requirement: Un evaluador no se repite en la misma postulación
Un evaluador MUST NOT tener dos evaluaciones de la misma postulación, aunque la anterior esté Anulada. El sistema MUST NOT ofrecerlo de nuevo y, si se elige repetido o ya asignado, MUST omitirlo antes de validar el mínimo. (HU-16 FA-6, RD-50)

#### Scenario: FA-6 Evaluador duplicado en la selección
- **GIVEN** una postulación sin evaluaciones
- **WHEN** el Coordinador elige al mismo evaluador dos veces y a otro evaluador
- **THEN** se crean dos evaluaciones, una por evaluador

#### Scenario: Evaluador ya asignado
- **GIVEN** una postulación con una evaluación Asignada al evaluador A
- **WHEN** el Coordinador elige al evaluador A otra vez, sin otro evaluador
- **THEN** A se omite, no se crea ninguna evaluación y la postulación sigue con una válida

#### Scenario: Evaluador con evaluación Anulada
- **GIVEN** un miembro activo cuya evaluación de una postulación fue Anulada
- **WHEN** el Coordinador consulta los evaluadores disponibles para esa postulación
- **THEN** ese miembro no aparece como opción

### Requirement: Sin evaluadores disponibles
Si para una postulación todos los miembros activos tienen conflicto o ya fueron asignados, el sistema MUST informar que debe incorporar un miembro al comité (HU-14) o autorizar la excepción de evaluador único. (HU-16 FA-4)

#### Scenario: FA-4 Sin evaluadores disponibles
- **GIVEN** un comité cuyos miembros activos tienen conflicto con el postulante o ya están asignados a la postulación
- **WHEN** el Coordinador consulta los evaluadores disponibles para esa postulación
- **THEN** la lista está vacía
- **AND** se informa que debe incorporar un miembro al comité o autorizar la excepción de evaluador único

### Requirement: Asignación atómica de postulaciones del ciclo
El sistema MUST asignar solo postulaciones del ciclo indicado que estén En evaluación. Si alguna postulación del lote no lo está o no cumple las reglas de asignación, MUST NOT asignar ninguna del lote y MUST informar cuál falló y por qué. (HU-16 paso 4, RD-48, RD-49)

#### Scenario: Una postulación del lote falla
- **GIVEN** dos postulaciones seleccionadas, una con dos evaluadores y otra con uno solo y sin justificación
- **WHEN** el Coordinador confirma
- **THEN** no se crea ninguna evaluación
- **AND** se informa que la segunda postulación necesita la justificación de la excepción

#### Scenario: Postulación que no está En evaluación
- **GIVEN** una postulación que no está En evaluación en el ciclo, o que es de otro ciclo
- **WHEN** se intenta asignarla
- **THEN** se rechaza y no se crea ninguna evaluación

### Requirement: Fecha límite de revisión en la primera asignación
En la primera asignación del ciclo, el Coordinador MUST fijar la fecha límite de revisión, que MUST ser posterior al momento de asignar. La primera asignación MUST abrir el periodo de revisión con esa fecha. Las asignaciones posteriores MUST NOT pedirla ni cambiarla. (HU-16 paso 2, RD-47)

#### Scenario: Primera asignación sin fecha límite
- **GIVEN** un ciclo sin asignaciones y con rúbrica Vigente
- **WHEN** el Coordinador asigna sin indicar la fecha límite de revisión
- **THEN** no se asigna y se informa que debe indicar la fecha límite de revisión

#### Scenario: Fecha límite pasada
- **GIVEN** un ciclo sin asignaciones
- **WHEN** el Coordinador indica una fecha límite anterior al momento actual
- **THEN** no se asigna y se informa que la fecha límite debe ser futura

#### Scenario: Asignación posterior conserva la fecha
- **GIVEN** un ciclo cuya primera asignación fijó la fecha límite
- **WHEN** el Coordinador asigna otra postulación indicando otra fecha
- **THEN** se asigna y la fecha límite de revisión no cambia

### Requirement: No se asigna con la revisión cerrada
El sistema MUST NOT asignar evaluadores si el periodo de revisión del ciclo está cerrado, y MUST informar que la revisión del ciclo ya se cerró. (HU-16 precondiciones, RD-55)

#### Scenario: Periodo de revisión cerrado
- **GIVEN** un ciclo con el periodo de revisión cerrado
- **WHEN** el Coordinador intenta asignar una postulación
- **THEN** no se asigna y se informa que la revisión del ciclo está cerrada

### Requirement: Bandeja de asignación del ciclo
Al abrir la asignación de evaluadores del ciclo, el sistema MUST mostrar el estado de la rúbrica, si es la primera asignación, la fecha límite si ya existe y cada postulación En evaluación con sus evaluaciones válidas y Anuladas, su mínimo y si Requiere reasignación. (HU-16 pasos 1 a 3, FA-3)

#### Scenario: Ver la bandeja
- **GIVEN** un ciclo con dos postulaciones En evaluación, una con dos evaluaciones Asignadas y otra sin evaluaciones
- **WHEN** el Coordinador abre la asignación de evaluadores del ciclo
- **THEN** ve ambas postulaciones con 2 y 0 evaluaciones válidas
- **AND** ve que el ciclo ya tiene fecha límite de revisión

### Requirement: Postulación que requiere reasignación
Una postulación MUST marcarse "Requiere reasignación" cuando tiene al menos una evaluación Anulada y sus evaluaciones válidas son menos que su mínimo: dos, o uno con excepción. La marca MUST desaparecer cuando se le asigna un sustituto que completa el mínimo. (HU-16 FA-3, CA-16.6, RD-54)

#### Scenario: CA-16.6 Reasignación
- **GIVEN** una postulación con una evaluación Anulada por conflicto y una válida
- **WHEN** el Coordinador consulta la bandeja
- **THEN** la postulación aparece como "Requiere reasignación"

#### Scenario: Sustituto asignado
- **GIVEN** una postulación que Requiere reasignación, con una evaluación Anulada y una válida
- **WHEN** el Coordinador le asigna un evaluador sustituto
- **THEN** la postulación queda con dos evaluaciones válidas y deja de Requerir reasignación

#### Scenario: Anulada con el mínimo cubierto
- **GIVEN** una postulación con una evaluación Anulada y dos válidas
- **WHEN** el Coordinador consulta la bandeja
- **THEN** la postulación no aparece como "Requiere reasignación"

### Requirement: Acceso a la asignación restringido al Coordinador responsable
Solo el Coordinador responsable del programa, con sesión iniciada con verificación en dos pasos, MUST poder consultar la bandeja y asignar evaluadores en los ciclos del programa. El servidor MUST verificarlo en cada operación a partir del token y MUST negar el acceso a cualquier otro usuario sin crear evaluaciones. Un ciclo de otro programa MUST tratarse como inexistente. (RF-37, RD-46)

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador que no es responsable del programa
- **WHEN** intenta asignar evaluadores en un ciclo de ese programa
- **THEN** se le niega el acceso y no se crea ninguna evaluación

#### Scenario: Miembro del comité intenta asignar
- **GIVEN** un usuario con rol de Miembro del comité evaluador
- **WHEN** intenta asignar evaluadores
- **THEN** se le niega el acceso

#### Scenario: Sesión sin verificación en dos pasos
- **GIVEN** un Coordinador responsable del programa con sesión sin verificación en dos pasos
- **WHEN** intenta asignar evaluadores
- **THEN** se le niega el acceso

### Requirement: Bitácora y notificación de la asignación
Los registros EvaluadorAsignado y ExcepcionDeEvaluadorUnicoAutorizada MUST quedar en la bitácora con el actor, el programa, el ciclo, la postulación, el evaluador o la justificación, la fecha y la hora, en la misma transacción que la asignación. Una asignación rechazada MUST NOT dejar registro ni notificación, y una falla al notificar MUST NOT revertir la asignación. (RN-03, RF-35, RF-31)

#### Scenario: Registro de la asignación
- **GIVEN** un Coordinador responsable del programa
- **WHEN** asigna una postulación a dos evaluadores
- **THEN** la bitácora contiene dos EvaluadorAsignado con el Coordinador, el programa, el ciclo, la postulación, el evaluador, la fecha límite, la fecha y la hora

#### Scenario: Asignación rechazada no deja rastro
- **GIVEN** una asignación rechazada por falta de justificación
- **WHEN** termina la operación
- **THEN** no se registra EvaluadorAsignado ni ExcepcionDeEvaluadorUnicoAutorizada y no se envía notificación

#### Scenario: Asignación simultánea del mismo evaluador
- **GIVEN** dos operaciones simultáneas que asignan la misma postulación al mismo evaluador
- **WHEN** ambas se confirman
- **THEN** solo una crea la evaluación y la otra informa que el caso fue modificado por otra persona

## MODIFIED Requirements

### Requirement: La primera asignación congela la rúbrica
Cuando se registra la primera asignación de evaluadores del ciclo, el sistema MUST cambiar la rúbrica de Vigente a Congelada y MUST registrar RubricaCongelada una sola vez. El sistema MUST NOT registrar la primera asignación si la rúbrica no está Vigente. La primera asignación MUST además fijar la fecha límite de revisión y abrir el periodo de revisión del ciclo. (RD-06, HU-15 paso 8, HU-16 paso 8, RD-41, RD-47)

#### Scenario: CA-15.4 Congelamiento
- **GIVEN** una rúbrica Vigente
- **WHEN** se registra la primera asignación de evaluadores del ciclo
- **THEN** la rúbrica queda Congelada
- **AND** se registra RubricaCongelada

#### Scenario: CA-16.5 Congela la rúbrica
- **GIVEN** una rúbrica Vigente y ninguna asignación en el ciclo
- **WHEN** el Coordinador registra la primera asignación con una fecha límite de revisión futura
- **THEN** la rúbrica queda Congelada
- **AND** el periodo de revisión queda abierto con esa fecha límite

#### Scenario: Asignaciones posteriores
- **GIVEN** una rúbrica Congelada por la primera asignación
- **WHEN** se registra otra asignación de evaluadores del ciclo
- **THEN** la rúbrica sigue Congelada y no se registra otro RubricaCongelada

#### Scenario: Asignar sin rúbrica Vigente (RD-41)
- **GIVEN** una rúbrica en Borrador
- **WHEN** se intenta registrar la primera asignación de evaluadores del ciclo
- **THEN** se rechaza informando que el ciclo necesita una rúbrica Vigente
- **AND** la rúbrica sigue en Borrador

### Requirement: Anulación de evaluaciones al desactivar un miembro
Al desactivar a un miembro, el sistema MUST cambiar a Anuladas sus evaluaciones Asignadas o En borrador del programa del comité, MUST conservar sin cambios sus evaluaciones Enviadas y MUST alertar al Coordinador que esas postulaciones necesitan reasignación (HU-16). La alerta MUST dejar de mostrarse cuando la postulación vuelve a tener su mínimo de evaluaciones válidas. (HU-14 FA-3, CA-14.4, RD-39, RD-54)

#### Scenario: CA-14.4 Desactivación
- **GIVEN** un miembro con una evaluación Asignada y otra Enviada
- **WHEN** se le desactiva
- **THEN** la Asignada pasa a Anulada y la Enviada se conserva
- **AND** el Coordinador recibe la alerta de que esa postulación necesita reasignación
- **AND** se registra MiembroDesactivadoDelComite y el miembro recibe la notificación de su retiro

#### Scenario: Evaluación En borrador
- **GIVEN** un miembro con una evaluación En borrador
- **WHEN** se le desactiva
- **THEN** esa evaluación pasa a Anulada

#### Scenario: Desactivación solo afecta al programa del comité
- **GIVEN** una persona miembro de los comités de los programas A y B, con evaluaciones Asignadas en ambos
- **WHEN** el Coordinador del programa A la desactiva de su comité
- **THEN** solo se anulan sus evaluaciones del programa A y sigue activa en el comité del programa B

#### Scenario: Alerta resuelta por reasignación (RD-54)
- **GIVEN** una postulación con una evaluación Anulada por desactivación del miembro y otra válida
- **WHEN** el Coordinador le asigna un evaluador sustituto
- **THEN** la postulación deja de aparecer en la alerta de reasignación
