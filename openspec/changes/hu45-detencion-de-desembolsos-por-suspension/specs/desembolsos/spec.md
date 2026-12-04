## ADDED Requirements

### Requirement: Detención de los desembolsos de una beca suspendida
Cuando una beca se suspende, el sistema MUST cambiar a Detenido todos sus desembolsos Programados, MUST dejar sin cambios los Pagados y MUST NOT liberar el presupuesto comprometido. (RF-21, HU-45, INV-CAL-10)

#### Scenario: CA-45.1 Detener los desembolsos (lado financiero)
- **GIVEN** una beca Activa con 2 desembolsos Programados
- **WHEN** el sistema recibe BecaSuspendida de esa beca
- **THEN** ambos desembolsos quedan Detenidos
- **AND** se registra DesembolsoDetenido por cada uno

#### Scenario: CA-45.2 Presupuesto intacto
- **GIVEN** una beca con 600 en desembolsos Programados
- **WHEN** se detienen
- **THEN** no se publica ningún evento que modifique el presupuesto comprometido del programa

#### Scenario: Los Pagados no cambian
- **GIVEN** una beca con un desembolso Pagado y uno Programado
- **WHEN** el sistema recibe BecaSuspendida
- **THEN** el Pagado permanece Pagado y el Programado queda Detenido

#### Scenario: Beca sin calendario
- **GIVEN** una beca sin desembolsos programados
- **WHEN** el sistema recibe BecaSuspendida
- **THEN** no hay desembolsos que detener y el estado de la beca se actualiza en el servicio

### Requirement: Consumo idempotente de BecaSuspendida
El sistema MUST procesar BecaSuspendida una sola vez por evento, MUST ignorar un evento con una versión de estado anterior a la ya registrada y MUST dejar el mismo resultado si el evento se entrega varias veces. (RNF de consistencia, HU-45 FA-3)

#### Scenario: Evento duplicado
- **GIVEN** un BecaSuspendida ya procesado
- **WHEN** llega de nuevo
- **THEN** el estado de los desembolsos queda igual y no se registran nuevos DesembolsoDetenido

#### Scenario: Evento fuera de orden
- **GIVEN** una beca cuya réplica ya refleja una reactivación posterior
- **WHEN** llega un BecaSuspendida con una versión de estado anterior
- **THEN** el sistema lo ignora

### Requirement: Información de la suspensión para el Becario
El sistema MUST conservar el motivo, lo que el becario debe resolver y la fecha de revisión de la suspensión recibidos en el evento, para mostrarlos con los desembolsos Detenidos. (RF-21, HU-49 FA-3)

#### Scenario: Datos de la suspensión
- **GIVEN** un BecaSuspendida con motivo, acción esperada y fecha de revisión 2027-01-15
- **WHEN** el sistema lo procesa
- **THEN** la información queda disponible para consultar los desembolsos Detenidos de la beca

### Requirement: Notificación a finanzas y bitácora de la detención
El sistema MUST registrar en la bitácora DesembolsoDetenido por cada desembolso, con la beca, la fecha y la hora, junto con el cambio, y MUST notificar al Administrador financiero los desembolsos detenidos solo si el cambio quedó guardado. (RN-03, HU-45)

#### Scenario: Notificación a finanzas
- **GIVEN** una beca con 2 desembolsos Programados que se detienen
- **WHEN** los cambios quedan guardados
- **THEN** el Administrador financiero recibe la lista de los 2 desembolsos detenidos

#### Scenario: Falla al registrar en la bitácora
- **GIVEN** una beca con desembolsos Programados
- **WHEN** el registro en la bitácora no puede guardarse
- **THEN** los desembolsos no cambian y el evento se reintenta