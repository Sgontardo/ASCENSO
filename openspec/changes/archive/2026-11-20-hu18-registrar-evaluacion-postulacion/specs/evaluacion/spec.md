## ADDED Requirements

### Requirement: Guardar el borrador de la evaluación
El evaluador MUST poder guardar lo ingresado en su evaluación sin completar todos los criterios: puntuaciones sin comentario, comentarios sin puntuación o criterios sin tocar. Cada guardado MUST reemplazar el borrador anterior, y la evaluación MUST quedar En borrador. Guardar el borrador MUST NOT registrar eventos en la bitácora del negocio. (RF-08, HU-18 FA-1, RD-65)

#### Scenario: FA-1 Guardar un borrador incompleto
- **GIVEN** una evaluación Asignada con la declaración sin conflicto registrada y una rúbrica de 3 criterios
- **WHEN** el evaluador guarda el borrador con la puntuación de un criterio, sin comentario
- **THEN** la evaluación queda En borrador con esa puntuación
- **AND** no se registra ningún evento en la bitácora

#### Scenario: Guardar otra vez reemplaza el borrador
- **GIVEN** una evaluación En borrador con notas en dos criterios
- **WHEN** el evaluador guarda el borrador con notas solo en el tercer criterio
- **THEN** el borrador queda solo con la nota del tercer criterio

#### Scenario: El evaluador recupera su borrador
- **GIVEN** una evaluación En borrador con notas guardadas
- **WHEN** el evaluador vuelve a abrir la postulación
- **THEN** ve sus puntuaciones y comentarios guardados junto con el expediente y la rúbrica

### Requirement: Enviar la evaluación completa
Cuando el evaluador envía su evaluación con todos los criterios completos, el sistema MUST calcular el puntaje del evaluador como la suma de cada nota normalizada a su rango por el peso del criterio, sobre 100, redondeada a 2 decimales. La evaluación MUST quedar Enviada con ese puntaje, y el sistema MUST mostrarla como evaluada en la bandeja. (RF-08, HU-18 pasos 4 a 9, CA-18.1)

#### Scenario: CA-18.1 Envío válido
- **GIVEN** una rúbrica de 3 criterios con rango 0–10 y pesos 40, 40 y 20
- **WHEN** el evaluador envía las notas 8, 6 y 10, con comentarios
- **THEN** la evaluación queda Enviada con puntaje 76,00

#### Scenario: Enviar sin borrador previo
- **GIVEN** una evaluación Asignada con la declaración sin conflicto registrada
- **WHEN** el evaluador envía todas las notas completas
- **THEN** la evaluación queda Enviada

#### Scenario: La bandeja muestra la evaluación como evaluada
- **GIVEN** una evaluación recién Enviada
- **WHEN** el evaluador abre su bandeja
- **THEN** la postulación aparece con la evaluación Enviada

### Requirement: Todos los criterios puntuados y comentados para enviar
El sistema MUST aceptar el envío solo si todos los criterios de la rúbrica tienen una puntuación y un comentario no vacío. Si falta alguno, MUST NOT enviar, MUST señalar los criterios incompletos con el mensaje "Debe puntuar y comentar todos los criterios antes de enviar" y MUST NOT guardar nada de lo enviado. (HU-18 FA-2, CA-18.2, RD-66)

#### Scenario: CA-18.2 Criterio faltante
- **GIVEN** una evaluación En borrador
- **WHEN** el evaluador la envía con un criterio sin puntuar
- **THEN** el envío se rechaza señalando ese criterio
- **AND** la evaluación sigue En borrador con su borrador anterior

#### Scenario: Criterio sin comentario
- **GIVEN** una evaluación Asignada
- **WHEN** el evaluador la envía con todas las puntuaciones y un comentario en blanco
- **THEN** el envío se rechaza señalando ese criterio y la evaluación sigue Asignada

### Requirement: Puntuación dentro del rango del criterio
Toda puntuación ingresada, al guardar el borrador o al enviar, MUST estar dentro del rango de su criterio y MUST corresponder a un criterio de la rúbrica del ciclo. Si no, el sistema MUST rechazar el guardado o el envío completo, indicando el rango permitido del criterio. La puntuación MUST admitir hasta 2 decimales, y el comentario hasta 2000 caracteres. (HU-18 FA-3, CA-18.3, RD-64, RD-67)

#### Scenario: CA-18.3 Fuera de rango
- **GIVEN** un criterio con rango 0–10
- **WHEN** el evaluador ingresa 12 y envía
- **THEN** el envío se rechaza indicando que el rango permitido es de 0 a 10

#### Scenario: Fuera de rango en el borrador
- **GIVEN** un criterio con rango 0–10
- **WHEN** el evaluador guarda el borrador con 12 en ese criterio
- **THEN** el guardado se rechaza y el borrador anterior no cambia

#### Scenario: Criterio que no es de la rúbrica
- **GIVEN** una evaluación con la declaración sin conflicto registrada
- **WHEN** el evaluador guarda una nota para un criterio que no pertenece a la rúbrica del ciclo
- **THEN** el guardado se rechaza

### Requirement: Declaración sin conflicto previa a evaluar
El sistema MUST rechazar el guardado y el envío de una evaluación sin la declaración sin conflicto registrada, indicando que primero debe declarar el conflicto de interés. (RN-02, HU-18 precondiciones, RD-63)

#### Scenario: Enviar sin declarar
- **GIVEN** una evaluación Asignada sin declaración
- **WHEN** el evaluador intenta guardar el borrador o enviar
- **THEN** el sistema lo rechaza indicando que primero debe declarar el conflicto de interés

### Requirement: Sin guardar ni enviar con la revisión cerrada
Con el periodo de revisión del ciclo cerrado, el sistema MUST NOT guardar ni enviar la evaluación, y MUST informar que la revisión del ciclo terminó. El vencimiento de la fecha límite de revisión, sin cierre del periodo, MUST NOT impedirlo. (HU-18 FA-4, RD-68)

#### Scenario: FA-4 Periodo de revisión cerrado
- **GIVEN** una evaluación En borrador y el periodo de revisión del ciclo cerrado
- **WHEN** el evaluador intenta enviar o guardar
- **THEN** el sistema lo rechaza informando que la revisión del ciclo terminó

#### Scenario: Fecha límite vencida con el periodo abierto (RD-68)
- **GIVEN** el periodo de revisión abierto con la fecha límite ya vencida
- **WHEN** el evaluador envía su evaluación completa
- **THEN** la evaluación queda Enviada

### Requirement: La evaluación Enviada no se modifica
Una evaluación Enviada MUST NOT admitir un nuevo borrador ni un nuevo envío: el sistema MUST rechazarlos informando que ya fue enviada, y sus notas y su puntaje MUST NOT cambiar. (HU-18 postcondiciones, CA-18.5)

#### Scenario: CA-18.5 Inmodificable
- **GIVEN** una evaluación Enviada
- **WHEN** el evaluador intenta cambiar una puntuación
- **THEN** el sistema lo rechaza y la evaluación conserva sus notas y su puntaje

### Requirement: Doble envío de la misma evaluación
Si la misma evaluación se envía dos veces, aun al mismo tiempo (doble clic o dos pestañas), solo el primer envío MUST tener efecto, y el segundo MUST informar que la evaluación ya fue enviada. (HU-18 FA-5, RD-70)

#### Scenario: FA-5 Doble envío simultáneo
- **GIVEN** una evaluación En borrador con todas las notas completas
- **WHEN** el evaluador envía la evaluación dos veces al mismo tiempo
- **THEN** un envío deja la evaluación Enviada y se registra un solo EvaluacionEnviada
- **AND** el otro informa que la evaluación ya fue enviada

### Requirement: La evaluación Anulada no se envía
Si la evaluación pasó a Anulada mientras el evaluador la completaba, por desactivación del miembro o por conflicto de interés, el sistema MUST rechazar el guardado y el envío. (HU-18 FA-6)

#### Scenario: FA-6 Evaluación anulada mientras evaluaba
- **GIVEN** una evaluación que pasó a Anulada porque el miembro fue desactivado
- **WHEN** el evaluador intenta enviarla
- **THEN** el sistema lo rechaza informando que la evaluación está anulada

### Requirement: Ceguera entre evaluadores
Mientras el periodo de revisión esté abierto, el sistema MUST NOT mostrar a un evaluador las puntuaciones, los comentarios ni el puntaje de otros evaluadores de la misma postulación. El evaluador MUST ver solo sus propias notas y su puntaje. (RN-08, HU-18 paso 2, CA-18.4, RD-69)

#### Scenario: CA-18.4 Ciego entre evaluadores
- **GIVEN** dos evaluaciones de la misma postulación, una de ellas Enviada
- **WHEN** el otro evaluador abre la postulación con el periodo abierto
- **THEN** no ve la puntuación, el comentario ni el puntaje de la primera
- **AND** ve solo sus propias notas

### Requirement: Evaluaciones independientes bajo concurrencia
Las evaluaciones de distintos evaluadores de una misma postulación MUST registrarse de forma independiente: dos envíos simultáneos MUST dejar ambas evaluaciones Enviadas sin que ninguna sobrescriba a la otra. (RNF de consistencia bajo concurrencia, CA-18.6)

#### Scenario: CA-18.6 Concurrencia
- **GIVEN** dos evaluadores con evaluaciones completas de la misma postulación
- **WHEN** envían sus evaluaciones al mismo tiempo
- **THEN** ambas quedan Enviadas, cada una con sus propias notas y su puntaje

### Requirement: Bitácora del envío sin las notas
Al enviar una evaluación, el sistema MUST registrar EvaluacionEnviada en la bitácora inmutable con el evaluador, la postulación, el puntaje, la fecha y la hora. La bitácora y los eventos publicados MUST NOT incluir las puntuaciones ni los comentarios por criterio, que quedan solo en la evaluación. El envío MUST NOT generar notificaciones. (RN-03, RN-08, HU-18 Bitácora)

#### Scenario: Envío registrado en la bitácora
- **GIVEN** una evaluación completa
- **WHEN** el evaluador la envía
- **THEN** la bitácora registra EvaluacionEnviada con el evaluador, la postulación, el puntaje, la fecha y la hora
- **AND** el registro no contiene puntuaciones ni comentarios por criterio

#### Scenario: Envío rechazado sin rastro
- **GIVEN** una evaluación con un criterio sin comentario
- **WHEN** el evaluador la envía
- **THEN** no se registra nada en la bitácora

### Requirement: Solo el evaluador asignado registra su evaluación
Solo el evaluador asignado, con rol de Miembro del comité y verificación en dos pasos, MUST poder guardar o enviar su evaluación. Para cualquier otro usuario, la evaluación MUST responderse como inexistente y quedar sin cambios. (RF-37, RD-56)

#### Scenario: Evaluación de otro evaluador
- **GIVEN** una evaluación asignada a otro evaluador
- **WHEN** un Miembro del comité intenta enviarla
- **THEN** el servidor responde que no existe y la evaluación no cambia

#### Scenario: Sin verificación en dos pasos
- **GIVEN** el evaluador asignado autenticado sin segundo factor
- **WHEN** intenta guardar su borrador
- **THEN** el servidor niega el acceso
