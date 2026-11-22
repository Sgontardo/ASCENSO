## ADDED Requirements

### Requirement: Avance de revisión sin puntuaciones
El Coordinador responsable MUST poder consultar el avance de revisión del ciclo: por cada postulación En evaluación, cuántas evaluaciones están Asignadas, En borrador, Enviadas y Anuladas, su mínimo, los evaluadores con evaluaciones pendientes y si puede cerrarse. Con el periodo abierto, el avance MUST NOT mostrar puntuaciones, comentarios ni puntajes. (RF-08, HU-19 pasos 1 y 2, CA-19.6, RD-76)

#### Scenario: CA-19.6 Coordinador sin puntuaciones antes del cierre
- **GIVEN** el periodo de revisión abierto y una evaluación Enviada
- **WHEN** el Coordinador consulta el avance
- **THEN** ve las cantidades por estado de cada postulación
- **AND** no ve puntuaciones, comentarios ni puntajes

#### Scenario: Avance con pendientes
- **GIVEN** una postulación con una evaluación Enviada y otra En borrador de Ana Pérez
- **WHEN** el Coordinador consulta el avance
- **THEN** ve 1 Enviada y 1 En borrador, con Ana Pérez entre los evaluadores pendientes, y que el ciclo no puede cerrarse

### Requirement: Cerrar el periodo de revisión
Cuando ninguna evaluación válida está pendiente y cada postulación En evaluación tiene el mínimo de evaluaciones Enviadas, el Coordinador MUST poder cerrar el periodo de revisión. El sistema MUST cerrarlo, registrar PeriodoDeRevisionCerrado y notificar el cierre a los evaluadores con evaluaciones Enviadas en el ciclo. (RF-08, HU-19 pasos 3 a 9, CA-19.1, RD-79)

#### Scenario: CA-19.1 Cierre válido
- **GIVEN** un ciclo cuyas postulaciones tienen todas al menos dos evaluaciones Enviadas y ninguna pendiente
- **WHEN** el Coordinador cierra la revisión
- **THEN** el periodo de revisión queda cerrado
- **AND** se registra PeriodoDeRevisionCerrado con los evaluadores del ciclo para notificarlos

#### Scenario: Una sola evaluación con excepción autorizada
- **GIVEN** una postulación con excepción de evaluador único y una evaluación Enviada
- **WHEN** el Coordinador cierra la revisión
- **THEN** el periodo de revisión queda cerrado

#### Scenario: Una Anulada no impide el cierre
- **GIVEN** una postulación con dos evaluaciones Enviadas y una Anulada por conflicto
- **WHEN** el Coordinador cierra la revisión
- **THEN** el periodo de revisión queda cerrado

### Requirement: Las evaluaciones pendientes impiden el cierre
Si alguna evaluación válida está Asignada o En borrador, el sistema MUST NOT cerrar el periodo y MUST informar "Existen {N} evaluaciones pendientes de envío" con la postulación y el evaluador de cada una. Las evaluaciones Anuladas MUST NOT contarse como pendientes. (HU-19 FA-1, CA-19.2, RD-72)

#### Scenario: CA-19.2 Pendientes bloquean
- **GIVEN** una evaluación En borrador
- **WHEN** el Coordinador intenta cerrar la revisión
- **THEN** el periodo sigue abierto
- **AND** se informa que existe 1 evaluación pendiente de envío, con su postulación y su evaluador

### Requirement: Postulaciones bajo el mínimo impiden el cierre
Si alguna postulación En evaluación tiene menos evaluaciones Enviadas que su mínimo, o ninguna evaluación, el sistema MUST NOT cerrar el periodo y MUST indicar esas postulaciones. Una postulación con alguna Anulada y bajo el mínimo MUST mostrarse como Requiere reasignación; una sin evaluaciones, como Sin evaluaciones asignadas. (HU-19 FA-2, RD-54, RD-73)

#### Scenario: FA-2 Postulación bajo el mínimo tras una anulación
- **GIVEN** una postulación con una evaluación Enviada y otra Anulada por conflicto, sin excepción
- **WHEN** el Coordinador intenta cerrar la revisión
- **THEN** el periodo sigue abierto, se indica la postulación y el avance la muestra como Requiere reasignación

#### Scenario: Postulación sin evaluaciones (RD-73)
- **GIVEN** una postulación En evaluación sin ninguna evaluación asignada
- **WHEN** el Coordinador intenta cerrar la revisión
- **THEN** el periodo sigue abierto y el avance la muestra como Sin evaluaciones asignadas

### Requirement: Solo cuentan las postulaciones En evaluación
El avance y el cierre MUST considerar solo las postulaciones del ciclo que están En evaluación según el contexto de Postulaciones. Las evaluaciones de postulaciones que ya no están En evaluación MUST NOT impedir el cierre. (HU-19 Requisito, RD-71)

#### Scenario: Postulación que salió de evaluación
- **GIVEN** una evaluación Asignada de una postulación que ya no está En evaluación y las demás postulaciones completas
- **WHEN** el Coordinador cierra la revisión
- **THEN** el periodo de revisión queda cerrado

### Requirement: El cierre es definitivo
Un periodo de revisión cerrado MUST NOT reabrirse. Intentar cerrarlo otra vez MUST rechazarse informando que ya está cerrado, e intentar cerrar un periodo que no se inició MUST rechazarse informando que la revisión no comenzó. (HU-19 postcondiciones, RD-74)

#### Scenario: Cerrar dos veces
- **GIVEN** el periodo de revisión cerrado
- **WHEN** el Coordinador intenta cerrarlo de nuevo
- **THEN** el sistema lo rechaza informando que la revisión ya está cerrada

#### Scenario: Cerrar sin asignaciones
- **GIVEN** un ciclo sin ninguna asignación de evaluadores
- **WHEN** el Coordinador intenta cerrar la revisión
- **THEN** el sistema lo rechaza informando que la revisión no comenzó

### Requirement: Sin cambios en las evaluaciones tras el cierre
Con el periodo de revisión cerrado, el sistema MUST rechazar el envío y el borrador de evaluaciones, las declaraciones de conflicto y las asignaciones de evaluadores. (HU-19 Requisito, CA-19.5, RD-55)

#### Scenario: CA-19.5 Sin nuevos envíos
- **GIVEN** el periodo de revisión cerrado
- **WHEN** un evaluador intenta enviar una evaluación
- **THEN** el sistema lo rechaza informando que la revisión del ciclo terminó

#### Scenario: Sin asignaciones tras el cierre
- **GIVEN** el periodo de revisión cerrado
- **WHEN** el Coordinador intenta asignar un evaluador
- **THEN** el sistema lo rechaza informando que la revisión del ciclo está cerrada

### Requirement: Visibilidad cruzada para el evaluador
Con el periodo cerrado, el evaluador cuya evaluación de una postulación está Enviada MUST poder ver las puntuaciones, los comentarios y el puntaje de las demás evaluaciones Enviadas de esa postulación, con el nombre de cada evaluador. Las evaluaciones Anuladas MUST NOT mostrarse. Con el periodo abierto, MUST rechazarse. (RN-08, HU-19 paso 8, CA-19.3, RD-75)

#### Scenario: CA-19.3 Visibilidad cruzada
- **GIVEN** el periodo cerrado y dos evaluaciones Enviadas de una postulación, de Ana Pérez y Luis Gómez
- **WHEN** Ana Pérez abre las puntuaciones del comité de esa postulación
- **THEN** ve las puntuaciones, los comentarios y el puntaje de Luis Gómez, con su nombre, junto a los suyos

#### Scenario: Puntuaciones cruzadas con el periodo abierto
- **GIVEN** el periodo de revisión abierto
- **WHEN** un evaluador pide las puntuaciones del comité de su postulación
- **THEN** el sistema lo rechaza informando que se muestran al cerrar la revisión

### Requirement: Sin acceso a puntuaciones de lo no evaluado
Con el periodo cerrado, el sistema MUST negar a un evaluador las puntuaciones de una postulación que no evaluó: si la evaluación es de otro evaluador, MUST responderse como inexistente; si su propia evaluación está Anulada, MUST negarse el acceso. (RN-02, RN-08, HU-19 CA-19.4, RD-56, RD-75)

#### Scenario: CA-19.4 Sin acceso a lo no evaluado
- **GIVEN** el periodo cerrado y una postulación que el evaluador no evaluó
- **WHEN** intenta ver sus puntuaciones
- **THEN** el sistema niega el acceso

#### Scenario: Evaluación propia anulada por conflicto
- **GIVEN** el periodo cerrado y la evaluación propia Anulada por conflicto de interés
- **WHEN** el evaluador pide las puntuaciones del comité de esa postulación
- **THEN** el sistema niega el acceso

### Requirement: Coordinador con todas las puntuaciones tras el cierre
Con el periodo cerrado, el avance de revisión MUST mostrar al Coordinador responsable todas las evaluaciones Enviadas de cada postulación, con el evaluador, las puntuaciones, los comentarios y el puntaje. (HU-19 paso 8, RD-76)

#### Scenario: El Coordinador ve las puntuaciones tras el cierre
- **GIVEN** el periodo de revisión cerrado
- **WHEN** el Coordinador consulta el avance
- **THEN** ve cada evaluación Enviada con su evaluador, sus puntuaciones, sus comentarios y su puntaje

### Requirement: Alerta de fecha límite vencida
Cuando vence la fecha límite de revisión con el periodo abierto y evaluaciones pendientes, un proceso programado MUST registrar FechaLimiteDeRevisionVencida con la cantidad de pendientes, una sola vez por ciclo, para notificar al Coordinador. El periodo MUST NOT cerrarse solo. (RF-26, HU-19 FA-3, RD-78)

#### Scenario: FA-3 Fecha límite vencida con pendientes
- **GIVEN** el periodo abierto, la fecha límite vencida y dos evaluaciones pendientes
- **WHEN** se ejecuta el proceso programado
- **THEN** se registra FechaLimiteDeRevisionVencida con 2 pendientes y el periodo sigue abierto

#### Scenario: La alerta no se repite
- **GIVEN** un ciclo cuya alerta de vencimiento ya se registró
- **WHEN** el proceso programado se ejecuta otra vez
- **THEN** no se registra otra alerta

#### Scenario: Sin pendientes no hay alerta
- **GIVEN** el periodo abierto, la fecha límite vencida y ninguna evaluación pendiente
- **WHEN** se ejecuta el proceso programado
- **THEN** no se registra ninguna alerta

### Requirement: Cierre consistente bajo concurrencia
El cierre MUST evaluar el avance sin cruzarse con envíos, declaraciones ni asignaciones en curso del mismo ciclo: lo que termina antes del cierre MUST contarse, y lo que llega después MUST encontrar el periodo cerrado. (RNF de consistencia bajo concurrencia, RD-77)

#### Scenario: Cierre y envío simultáneos
- **GIVEN** un ciclo con una única evaluación pendiente
- **WHEN** el evaluador la envía al mismo tiempo que el Coordinador cierra la revisión
- **THEN** o el envío se registra y el cierre se acepta, o el cierre se rechaza por la pendiente; nunca queda el periodo cerrado con una evaluación pendiente

### Requirement: Bitácora del cierre
El cierre MUST quedar en la bitácora inmutable como PeriodoDeRevisionCerrado con el Coordinador, el ciclo y la fecha y hora; la alerta de vencimiento, como FechaLimiteDeRevisionVencida con el sistema como actor. Un cierre rechazado MUST NOT dejar registro. (RN-03, HU-19 Bitácora)

#### Scenario: Cierre registrado en la bitácora
- **GIVEN** un ciclo listo para cerrar
- **WHEN** el Coordinador cierra la revisión
- **THEN** la bitácora registra PeriodoDeRevisionCerrado con el Coordinador como actor

#### Scenario: Cierre rechazado sin rastro
- **GIVEN** un ciclo con una evaluación pendiente
- **WHEN** el Coordinador intenta cerrar la revisión
- **THEN** no se registra nada en la bitácora

### Requirement: Acceso al cierre restringido al Coordinador responsable
Solo el Coordinador responsable del programa, con verificación en dos pasos, MUST poder consultar el avance y cerrar el periodo de revisión. (RF-37, HU-19 precondiciones, RD-46)

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador que no es responsable del programa
- **WHEN** intenta cerrar la revisión del ciclo
- **THEN** el servidor niega el acceso y el periodo sigue abierto

#### Scenario: Miembro del comité en el avance
- **GIVEN** un Miembro del comité autenticado
- **WHEN** consulta el avance de revisión
- **THEN** el servidor niega el acceso
