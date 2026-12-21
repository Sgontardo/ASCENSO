## ADDED Requirements

### Requirement: Solicitud de pausa de una beca Activa o Renovada
El sistema MUST aceptar la solicitud de pausa solo de una beca Activa o Renovada, con motivo, fecha de inicio, fecha de fin y un justificante guardado en el almacenamiento de la Fundación; MUST registrarla Pendiente y registrar PausaSolicitada, sin cambiar la beca ni sus desembolsos programados. (RF-27, RN-21, INV-BEC-11)

#### Scenario: CA-59.1 Solicitud válida
- **GIVEN** un máximo de 180 días calendario
- **WHEN** el Becario solicita una pausa del 2027-03-01 al 2027-06-30 por licencia médica con su constancia
- **THEN** queda Pendiente y el Coordinador es notificado

#### Scenario: CA-59.4 Sin cambio de estado
- **GIVEN** una solicitud Pendiente
- **WHEN** se consulta la beca
- **THEN** sigue Activa y sus desembolsos Programados

#### Scenario: CA-59.5 Justificante guardado
- **GIVEN** una solicitud registrada
- **WHEN** se revisan sus archivos
- **THEN** el justificante está en el servicio de archivos de la Fundación asociado a la beca

### Requirement: Validación de fechas y duración
El sistema MUST rechazar la solicitud si el inicio está en el pasado, si el fin no es posterior al inicio o si la duración, sumando las extensiones, excede la duración máxima de pausa del programa, e MUST informar el máximo. (FA-1, FA-4 de HU-60)

#### Scenario: CA-59.2 Excede el máximo
- **GIVEN** un máximo de 180 días calendario
- **WHEN** se solicita una pausa de 240 días
- **THEN** el sistema la rechaza e informa el máximo

#### Scenario: Inicio en el pasado
- **GIVEN** una fecha de inicio anterior a hoy
- **WHEN** el Becario envía la solicitud
- **THEN** el sistema la rechaza

#### Scenario: Fin anterior al inicio
- **GIVEN** una fecha de fin igual o anterior al inicio
- **WHEN** el Becario envía la solicitud
- **THEN** el sistema la rechaza

#### Scenario: Extensión que supera el máximo
- **GIVEN** una pausa aprobada de 120 días y un máximo de 180 días
- **WHEN** el Becario solicita una extensión contigua de 90 días
- **THEN** el sistema la rechaza e informa el máximo

### Requirement: Justificante obligatorio y válido
El sistema MUST rechazar la solicitud sin justificante o con un archivo inválido e MUST indicar qué debe adjuntarse. (FA-2, RD-01)

#### Scenario: CA-59.3 Justificante obligatorio
- **GIVEN** una solicitud sin justificante
- **WHEN** el Becario la envía
- **THEN** no se registra e indica qué adjuntar

### Requirement: Estado de la beca y una sola solicitud pendiente
El sistema MUST rechazar la solicitud de una beca Suspendida, Otorgada, Concluida o Revocada, informando el estado, y MUST NOT permitir una segunda solicitud mientras haya una Pendiente. (FA-3, INV-BEC-11)

#### Scenario: Beca que no está Activa ni Renovada
- **GIVEN** una beca Suspendida
- **WHEN** el Becario solicita una pausa
- **THEN** el sistema la rechaza e informa el estado

#### Scenario: Segunda solicitud
- **GIVEN** una solicitud de pausa Pendiente
- **WHEN** el Becario envía otra
- **THEN** el sistema la rechaza

### Requirement: Retiro de la solicitud
Mientras esté Pendiente, el Becario MUST poder retirar la solicitud y el retiro MUST quedar registrado como SolicitudDePausaRetirada. (FA-4)

#### Scenario: Retiro
- **GIVEN** una solicitud Pendiente
- **WHEN** el Becario la retira
- **THEN** queda retirada y se registra SolicitudDePausaRetirada

#### Scenario: Retiro de una solicitud ya decidida
- **GIVEN** una solicitud Aprobada
- **WHEN** el Becario intenta retirarla
- **THEN** el sistema lo rechaza

### Requirement: Aviso urgente
Si la fecha de inicio es en menos de 3 días (configurable), el sistema MUST advertir al Coordinador que la decisión es urgente. (FA-5)

#### Scenario: Inicio próximo
- **GIVEN** una solicitud con inicio en 2 días
- **WHEN** se registra
- **THEN** el Coordinador recibe el aviso marcado como urgente

### Requirement: Titularidad del Becario en las solicitudes de pausa
El sistema MUST permitir solicitar, consultar y retirar pausas solo al Becario titular, a partir de su sesión, y MUST negar cualquier otro acceso sin modificar nada. (RD-23)

#### Scenario: Pausa de otra beca
- **GIVEN** un Becario autenticado
- **WHEN** intenta solicitar la pausa de la beca de otro becario
- **THEN** el sistema le niega el acceso

### Requirement: Bitácora y notificación
Cada solicitud y cada retiro MUST quedar en la bitácora con el actor, la beca, las fechas, la fecha y la hora mediante PausaSolicitada o SolicitudDePausaRetirada, guardados junto con el cambio. Los registros MUST NOT poder editarse ni eliminarse. El sistema MUST notificar al Coordinador y confirmar al Becario; una falla al notificar MUST NOT revertir la solicitud. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** una solicitud válida
- **WHEN** se guarda
- **THEN** la bitácora contiene PausaSolicitada con el Becario, la beca, las fechas, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** una solicitud registrada
- **WHEN** falla el envío al Coordinador
- **THEN** la solicitud queda guardada y la notificación se reintenta
