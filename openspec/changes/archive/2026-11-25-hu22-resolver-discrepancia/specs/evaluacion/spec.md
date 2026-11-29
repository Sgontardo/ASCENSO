# Spec Delta

## ADDED Requirements

### Requirement: Consulta de la discrepancia y sus opciones
El Coordinador responsable MUST poder consultar una postulación En discrepancia con sus evaluaciones Enviadas, evaluadores, puntuaciones, comentarios, puntajes y consolidado. La consulta MUST indicar la fecha límite de una adicional pendiente y los miembros elegibles; si no hay ninguno, MUST ofrecer solo confirmar el puntaje o incorporar un miembro (HU-14). (HU-22 paso 1, FA-3)

#### Scenario: El Coordinador revisa las evaluaciones
- **GIVEN** un ranking Preliminar con una postulación En discrepancia y evaluaciones Enviadas de 85,00 y 60,00 con comentarios
- **WHEN** el Coordinador abre la discrepancia
- **THEN** ve ambas evaluaciones con evaluador, puntuaciones, comentarios y puntaje, el consolidado 72,50 y las dos formas de resolución disponibles

#### Scenario: FA-3 Sin miembros disponibles
- **GIVEN** una postulación En discrepancia cuyos miembros activos ya la evaluaron o tienen conflicto con el postulante
- **WHEN** el Coordinador abre la discrepancia
- **THEN** la lista de miembros elegibles está vacía
- **AND** solo se le ofrece confirmar el puntaje con justificación o incorporar un miembro mediante HU-14

### Requirement: Solicitud de una evaluación adicional
Con la postulación En discrepancia y el ranking Preliminar, el Coordinador MUST poder elegir un miembro activo que no tenga conflicto ni ninguna evaluación previa de esa postulación y fijar una fecha límite futura. El sistema MUST crear una evaluación Asignada, registrar `EvaluacionAdicionalSolicitada` y publicar el aviso al miembro con esa fecha. (RN-02, RN-03, HU-22 pasos 2 y 3)

#### Scenario: Solicitud válida con revisión Cerrada
- **GIVEN** una postulación En discrepancia, el ranking Preliminar y un tercer miembro activo sin conflicto ni evaluación previa
- **WHEN** el Coordinador solicita una adicional con fecha límite futura
- **THEN** la evaluación queda Asignada sin reabrir la revisión ni cambiar su fecha límite
- **AND** se registra `EvaluacionAdicionalSolicitada` y se publica el aviso al miembro con la fecha límite propia

#### Scenario: Miembro no elegible
- **GIVEN** un miembro inactivo, con conflicto o con una evaluación previa de la postulación, incluida una Anulada
- **WHEN** se solicita directamente una adicional para ese miembro
- **THEN** el servidor rechaza la solicitud y no crea evaluación, bitácora ni aviso

#### Scenario: Fecha límite no futura
- **GIVEN** un miembro elegible
- **WHEN** el Coordinador fija una fecha límite anterior o igual al momento actual
- **THEN** la solicitud se rechaza sin crear la evaluación

### Requirement: Resolución mediante una evaluación adicional
Al enviarse a tiempo la adicional asignada, el sistema MUST incluir su puntaje con todas las demás evaluaciones Enviadas, recalcular el consolidado y el ranking Preliminar, quitar entonces la marca y registrar `DiscrepanciaResuelta` con forma `EvaluacionAdicional`. Una consolidación posterior MUST reevaluar esa resolución conforme a RD-87. (HU-22 paso 5, CA-22.1, RD-92)

#### Scenario: CA-22.1 Evaluación adicional
- **GIVEN** una postulación con evaluaciones Enviadas de 85,00 y 60,00, umbral 20,00 y marca En discrepancia
- **WHEN** el tercer evaluador envía a tiempo su evaluación adicional con puntaje 70,00
- **THEN** el consolidado es 71,67, la marca se quita y el ranking sigue Preliminar recalculado
- **AND** se registra `DiscrepanciaResuelta` con forma `EvaluacionAdicional`

#### Scenario: RD-92 La diferencia restante no impide la resolución inmediata
- **GIVEN** el caso CA-22.1, cuya diferencia entre 85,00 y 60,00 sigue siendo 25,00 tras la adicional
- **WHEN** termina el envío que resuelve
- **THEN** la posición queda con `EnDiscrepancia` falso y forma `EvaluacionAdicional`, aunque 25,00 supere el umbral

#### Scenario: Una consolidación posterior reevalúa
- **GIVEN** la discrepancia anterior ya resuelta mediante `EvaluacionAdicional`
- **WHEN** el Coordinador ejecuta después otra consolidación con los mismos tres puntajes y umbral 20,00
- **THEN** la discrepancia de 25,00 vuelve a quedar pendiente conforme a HU-21 FA-3

### Requirement: Confirmación del puntaje con decisión justificada
El Coordinador MUST poder confirmar el consolidado de una postulación En discrepancia con una justificación no vacía. El sistema MUST quitar la marca sin cambiar el consolidado ni las evaluaciones y registrar `DiscrepanciaResuelta` con forma `DecisionJustificada` y la justificación; recálculos posteriores MUST conservarla. (RN-03, HU-22 FA-1, CA-22.2)

#### Scenario: CA-22.2 y FA-1 Decisión justificada
- **GIVEN** una postulación En discrepancia con consolidado 72,50
- **WHEN** el Coordinador confirma con la justificación "Los comentarios explican la diferencia de criterio"
- **THEN** la marca se quita, el consolidado sigue siendo 72,50 y las evaluaciones no cambian
- **AND** la bitácora contiene `DiscrepanciaResuelta`, la forma `DecisionJustificada` y esa justificación

#### Scenario: CA-22.3 y FA-2 Sin justificación
- **GIVEN** una postulación En discrepancia
- **WHEN** el Coordinador intenta confirmar sin justificación o con solo espacios
- **THEN** el sistema no resuelve, mantiene la marca y no registra `DiscrepanciaResuelta`

### Requirement: Una sola vía de resolución activa por postulación
Mientras una adicional esté Asignada o En borrador y no vencida, el sistema MUST NOT aceptar otra solicitud ni una decisión justificada para la misma postulación. Si vence o queda Anulada, el Coordinador MUST poder elegir nuevamente cualquiera de las dos vías. Solo el envío de esa adicional asignada MUST resolver por esta forma. La exclusión entre vías MUST validarse de forma atómica por ciclo. (RD-93)

#### Scenario: Solicitud o confirmación con una adicional vigente
- **GIVEN** una postulación con una adicional Asignada cuya fecha límite no venció
- **WHEN** el Coordinador pide otra adicional o intenta confirmar el puntaje
- **THEN** el sistema rechaza la operación y conserva la adicional y la marca actuales

#### Scenario: Conflicto declarado por el evaluador adicional
- **GIVEN** una adicional Asignada
- **WHEN** su evaluador declara conflicto antes de enviarla
- **THEN** la adicional queda Anulada, la marca sigue y no se registra `DiscrepanciaResuelta`
- **AND** el Coordinador puede pedir otra adicional o confirmar con justificación

#### Scenario: Dos solicitudes simultáneas con evaluadores distintos
- **GIVEN** dos solicitudes de evaluación adicional para la misma postulación En discrepancia, cada una con un evaluador elegible distinto
- **WHEN** se procesan al mismo tiempo
- **THEN** solo una crea la adicional y la otra informa que el caso fue modificado

### Requirement: Evaluaciones Enviadas intocables al resolver
El sistema MUST NOT permitir modificar, excluir del consolidado ni descartar evaluaciones Enviadas para resolver una discrepancia, por ningún actor ni vía. Toda resolución MUST conservar sus notas, comentarios, puntaje e historial. (RN-03, HU-22 requisito OpenSpec, FA-5, CA-22.4)

#### Scenario: CA-22.4 y FA-5 Intento de modificación
- **GIVEN** una evaluación Enviada de una postulación En discrepancia
- **WHEN** el Coordinador intenta cambiar sus notas, comentarios o puntaje
- **THEN** el sistema lo rechaza y la evaluación conserva íntegramente su contenido

#### Scenario: Intento de exclusión o descarte
- **GIVEN** evaluaciones Enviadas de 85,00 y 60,00
- **WHEN** el Coordinador intenta excluir una para eliminar la discrepancia o alterar el consolidado
- **THEN** el sistema lo rechaza y ambas siguen contando en el consolidado y en la discrepancia

### Requirement: Expediente del evaluador adicional sin antecedentes de puntuación
Al abrir una adicional, el miembro MUST recibir el expediente y la rúbrica sin puntuaciones, comentarios ni puntajes de evaluaciones anteriores. Esta ceguera MUST aplicarse en el servidor y mantenerse después de su propio envío. (RN-02, RN-08, HU-22 paso 4, CA-22.5)

#### Scenario: CA-22.5 Evaluador adicional ciego
- **GIVEN** una adicional Asignada y dos evaluaciones anteriores Enviadas con puntuaciones y comentarios
- **WHEN** el miembro declara sin conflicto y abre el expediente
- **THEN** ve el expediente, la rúbrica y únicamente sus propias notas
- **AND** no recibe puntuaciones, comentarios ni puntajes anteriores

### Requirement: Vencimiento de la evaluación adicional
Si una adicional no está Enviada al vencer su fecha límite, un proceso programado MUST avisar una sola vez al Coordinador. La marca MUST conservarse y el ranking MUST NOT poder emitirse; el sistema MUST NOT reabrir la revisión ni cambiar el estado de la evaluación a uno distinto de los oficiales. (HU-22 FA-4, RF-26, RD-94)

#### Scenario: FA-4 La adicional no llega a tiempo
- **GIVEN** una adicional Asignada o En borrador cuya fecha límite venció
- **WHEN** se ejecuta el proceso programado
- **THEN** el Coordinador recibe un único aviso con la postulación y la fecha vencida
- **AND** la marca sigue, el ranking permanece Preliminar y no puede emitirse
- **AND** el Coordinador puede pedir otra adicional o confirmar con justificación

#### Scenario: El aviso de vencimiento no se repite
- **GIVEN** una adicional cuyo vencimiento ya fue notificado
- **WHEN** el proceso vuelve a ejecutarse
- **THEN** no publica otro aviso para esa evaluación

#### Scenario: Adicional enviada a tiempo
- **GIVEN** una adicional Enviada antes de su fecha límite
- **WHEN** el proceso se ejecuta después de esa fecha
- **THEN** no se publica aviso de vencimiento

### Requirement: Precondiciones y acceso a la resolución
Solo el Coordinador responsable con JWT, rol y 2FA MUST consultar y resolver. Ambas vías exigen postulación En discrepancia, ranking Preliminar y ausencia de conflicto del Coordinador con el postulante. El servidor MUST rechazar cualquier otro caso sin efectos; un ciclo de otro programa MUST tratarse como inexistente. (RN-02, RF-37, HU-22 precondiciones)

#### Scenario: Ranking no Preliminar o postulación sin marca
- **GIVEN** un ranking Emitido o una postulación que no está En discrepancia
- **WHEN** el Coordinador intenta pedir una adicional o confirmar el puntaje
- **THEN** el sistema rechaza la operación sin crear evaluaciones ni registros

#### Scenario: Coordinador con conflicto
- **GIVEN** un Coordinador responsable que declaró conflicto con el postulante
- **WHEN** intenta pedir una adicional o confirmar el puntaje
- **THEN** se le niega la decisión y la discrepancia permanece sin cambios

#### Scenario: Acceso fuera de alcance o sin segundo factor
- **GIVEN** un Coordinador de otro programa, un usuario sin rol de Coordinador o sin 2FA
- **WHEN** intenta consultar o resolver la discrepancia
- **THEN** recibe acceso denegado o recurso no encontrado, según el alcance, sin revelar datos ni producir cambios

### Requirement: Atomicidad de bitácora, ranking y avisos
`EvaluacionAdicionalSolicitada` y `DiscrepanciaResuelta` MUST guardarse en bitácora con actor, fecha y datos de la resolución, en la misma transacción que su cambio. Los avisos MUST salir por outbox sin revertir el negocio si falla su entrega. Un rechazo MUST NOT dejar registros, y el resumen final MUST NOT alertar discrepancias ya resueltas. (RN-03, RF-35, RD-95)

#### Scenario: Falla de bitácora al resolver
- **GIVEN** una resolución válida por cualquiera de las dos formas
- **WHEN** no puede confirmarse la bitácora
- **THEN** tampoco se confirman la resolución, la evaluación adicional ni el recálculo del ranking

#### Scenario: Operación rechazada sin rastro
- **GIVEN** una confirmación sin justificación o una solicitud con miembro no elegible
- **WHEN** termina la operación
- **THEN** no se registra `EvaluacionAdicionalSolicitada` ni `DiscrepanciaResuelta` y no se publica aviso

#### Scenario: Falla temporal de entrega del aviso
- **GIVEN** una solicitud de adicional confirmada con su bitácora y outbox
- **WHEN** falla temporalmente la entrega al servicio de notificaciones
- **THEN** la evaluación Asignada y la bitácora permanecen guardadas y el mensaje se conserva para reintento

#### Scenario: RD-95 Resumen final sin alerta de una discrepancia resuelta
- **GIVEN** una adicional cuyo puntaje mantiene la diferencia por encima del umbral
- **WHEN** el envío recalcula y resuelve la discrepancia en la misma operación
- **THEN** el evento de ranking recalculado no incluye esa postulación como discrepancia pendiente de alertar

## MODIFIED Requirements

### Requirement: No se asigna con la revisión cerrada
El sistema MUST NOT asignar evaluadores mediante HU-16 si el periodo de revisión del ciclo está cerrado, y MUST informar que la revisión del ciclo ya se cerró. La única excepción MUST ser la asignación de una evaluación adicional solicitada conforme a HU-22, sin reabrir el periodo ni alterar su fecha límite. (HU-16 precondiciones, RD-55; HU-22, RD-91)

#### Scenario: Periodo de revisión cerrado
- **GIVEN** un ciclo con el periodo de revisión cerrado
- **WHEN** el Coordinador intenta asignar una postulación mediante HU-16
- **THEN** no se asigna y se informa que la revisión del ciclo está cerrada

#### Scenario: RD-91 Excepción de evaluación adicional
- **GIVEN** un ciclo con revisión Cerrada, ranking Preliminar y una postulación En discrepancia
- **WHEN** el Coordinador solicita una adicional válida conforme a HU-22
- **THEN** se crea la evaluación Asignada con su fecha límite propia
- **AND** el periodo sigue Cerrado y la fecha límite de revisión no cambia

### Requirement: Sin declaraciones con la revisión cerrada
Con el periodo de revisión cerrado, el sistema MUST NOT registrar declaraciones de evaluaciones ordinarias y MUST sugerir informar al Coordinador por mensajería. Solo una adicional de HU-22 MUST permitir declarar antes de su envío y hasta su fecha límite; una adicional vencida o ya Enviada MUST rechazarlas. El vencimiento de la fecha límite de revisión, sin cierre, MUST NOT impedir declarar. (HU-17 FA-5, RD-62; HU-22, RD-91)

#### Scenario: FA-5 Periodo de revisión cerrado
- **GIVEN** una evaluación Asignada ordinaria de un ciclo con el periodo de revisión cerrado
- **WHEN** el evaluador intenta declarar conflicto de interés
- **THEN** no se registra nada y se le sugiere informar al Coordinador por mensajería

#### Scenario: Fecha límite vencida con el periodo abierto (RD-62)
- **GIVEN** una evaluación Asignada cuya fecha límite de revisión ya pasó, con el periodo de revisión abierto
- **WHEN** el evaluador declara sin conflicto
- **THEN** la declaración se registra

#### Scenario: RD-91 Declaración de una adicional vigente
- **GIVEN** una adicional Asignada o En borrador, con revisión Cerrada y fecha límite propia no vencida
- **WHEN** su evaluador registra la declaración con o sin conflicto antes de enviarla
- **THEN** la declaración se acepta conforme a HU-17 y la revisión permanece Cerrada

#### Scenario: Declaración de una adicional vencida o enviada
- **GIVEN** una adicional vencida o ya Enviada con la revisión Cerrada
- **WHEN** su evaluador intenta registrar o cambiar una declaración
- **THEN** el sistema lo rechaza y la evaluación no cambia

### Requirement: Bandeja del evaluador
El Miembro del comité MUST ver en su bandeja sus evaluaciones no Anuladas de todos los programas en que integra el comité, con el nombre del postulante, la universidad, la carrera, el estado, si ya declaró y la fecha límite aplicable: la de revisión para una ordinaria o la fecha propia para una adicional. (HU-17 paso 1, RD-60; HU-22, RD-91)

#### Scenario: Ver la bandeja
- **GIVEN** un evaluador con una evaluación Asignada en el programa A, otra en el programa B y una Anulada
- **WHEN** abre su bandeja
- **THEN** ve las dos evaluaciones no Anuladas con el nombre, la universidad y la carrera del postulante
- **AND** no ve la evaluación Anulada

#### Scenario: Fecha límite de una adicional
- **GIVEN** un ciclo con revisión Cerrada y una adicional cuya fecha límite propia aún no vence
- **WHEN** el miembro abre su bandeja
- **THEN** la adicional aparece como Asignada o En borrador y muestra su fecha límite propia, no la fecha de revisión del ciclo

### Requirement: Sin guardar ni enviar con la revisión cerrada
Con el periodo cerrado, el sistema MUST NOT guardar ni enviar evaluaciones ordinarias y MUST informar que la revisión terminó. Solo una adicional de HU-22 MUST aceptar borrador y envío antes de su fecha límite; una adicional vencida MUST rechazarlos. El vencimiento de la fecha límite de revisión, sin cierre del periodo, MUST NOT impedirlo. (HU-18 FA-4, RD-68; HU-22, RD-91)

#### Scenario: FA-4 Periodo de revisión cerrado
- **GIVEN** una evaluación En borrador ordinaria y el periodo de revisión del ciclo cerrado
- **WHEN** el evaluador intenta enviar o guardar
- **THEN** el sistema lo rechaza informando que la revisión del ciclo terminó

#### Scenario: Fecha límite vencida con el periodo abierto (RD-68)
- **GIVEN** el periodo de revisión abierto con la fecha límite ya vencida
- **WHEN** el evaluador envía su evaluación completa
- **THEN** la evaluación queda Enviada

#### Scenario: RD-91 Envío de una adicional vigente
- **GIVEN** una adicional Asignada o En borrador con declaración sin conflicto, revisión Cerrada y fecha propia no vencida
- **WHEN** el miembro guarda su borrador o envía la evaluación completa
- **THEN** el sistema lo acepta aplicando las mismas validaciones de HU-18 y la revisión permanece Cerrada

#### Scenario: Adicional vencida no admite notas
- **GIVEN** una adicional Asignada o En borrador cuya fecha límite propia venció
- **WHEN** el miembro intenta guardar o enviar
- **THEN** el sistema lo rechaza sin cambiar notas, puntaje ni estado y la discrepancia sigue pendiente

### Requirement: Sin cambios en las evaluaciones tras el cierre
Con el periodo cerrado, el sistema MUST rechazar envíos y borradores ordinarios, sus declaraciones y las asignaciones de HU-16. MUST aceptar únicamente las operaciones de una adicional HU-22 expresamente permitidas antes de su fecha límite, sin reabrir el periodo. Las Enviadas MUST conservarse sin cambios. (HU-19 Requisito, CA-19.5, RD-55; HU-22, RD-91)

#### Scenario: CA-19.5 Sin nuevos envíos
- **GIVEN** el periodo de revisión cerrado
- **WHEN** un evaluador intenta enviar una evaluación ordinaria
- **THEN** el sistema lo rechaza informando que la revisión del ciclo terminó

#### Scenario: Sin asignaciones tras el cierre
- **GIVEN** el periodo de revisión cerrado
- **WHEN** el Coordinador intenta asignar un evaluador mediante HU-16
- **THEN** el sistema lo rechaza informando que la revisión del ciclo está cerrada

#### Scenario: Excepción limitada a la adicional
- **GIVEN** una adicional vigente solicitada conforme a HU-22
- **WHEN** el miembro declara, guarda o envía antes de su fecha límite
- **THEN** solo esa evaluación admite la operación
- **AND** las demás evaluaciones y el periodo Cerrado no cambian

### Requirement: Visibilidad cruzada para el evaluador
Con el periodo cerrado, el evaluador ordinario cuya evaluación está Enviada MUST poder ver las demás evaluaciones Enviadas con nombre, notas, comentarios y puntaje; las Anuladas MUST NOT mostrarse. El evaluador adicional MUST NOT recibir nunca puntuaciones previas por esta vía, incluso tras enviar. Con el periodo abierto, MUST rechazarse. (RN-08, HU-19 CA-19.3, RD-75; HU-22 CA-22.5)

#### Scenario: CA-19.3 Visibilidad cruzada
- **GIVEN** el periodo cerrado y dos evaluaciones ordinarias Enviadas de una postulación, de Ana Pérez y Luis Gómez
- **WHEN** Ana Pérez abre las puntuaciones del comité de esa postulación
- **THEN** ve las puntuaciones, los comentarios y el puntaje de Luis Gómez, con su nombre, junto a los suyos

#### Scenario: Puntuaciones cruzadas con el periodo abierto
- **GIVEN** el periodo de revisión abierto
- **WHEN** un evaluador pide las puntuaciones del comité de su postulación
- **THEN** el sistema lo rechaza informando que se muestran al cerrar la revisión

#### Scenario: CA-22.5 El adicional no recibe puntuaciones cruzadas
- **GIVEN** el periodo cerrado y una adicional Asignada o ya Enviada
- **WHEN** su evaluador solicita directamente las puntuaciones del comité
- **THEN** el servidor le niega el acceso a las puntuaciones anteriores
- **AND** no recibe sus notas, comentarios ni puntajes, aunque su propia adicional ya esté Enviada
