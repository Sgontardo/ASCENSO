## ADDED Requirements

### Requirement: Reanudación de los desembolsos de una beca reactivada
Cuando una beca se reactiva, el sistema MUST devolver a Programado los desembolsos Detenidos del periodo vigente, MUST cancelar los Detenidos de periodos ya cerrados y MUST dejar sin cambios los Pagados. (RF-21, HU-47, INV-CAL-11)

#### Scenario: CA-47.1 Reanudación
- **GIVEN** una beca Suspendida con 2 desembolsos Detenidos del periodo vigente
- **WHEN** el sistema recibe BecaReactivada
- **THEN** los 2 desembolsos quedan Programados
- **AND** se registra DesembolsoReanudado por cada uno

#### Scenario: CA-47.4 Periodo cerrado
- **GIVEN** un desembolso Detenido de 300 de un periodo ya terminado
- **WHEN** el sistema recibe BecaReactivada
- **THEN** ese desembolso queda Cancelado
- **AND** se publica DesembolsoCancelado para que el disponible del programa suba 300

#### Scenario: FA-3 Fecha vencida
- **GIVEN** un desembolso Detenido cuya fecha ya pasó
- **WHEN** el sistema recibe BecaReactivada
- **THEN** queda Programado con la fecha de hoy para que el Administrador financiero la ajuste

#### Scenario: Los Pagados no cambian
- **GIVEN** una beca con un Pagado, un Detenido del periodo vigente y un Detenido de un periodo cerrado
- **WHEN** el sistema recibe BecaReactivada
- **THEN** el Pagado permanece, el primer Detenido queda Programado y el segundo Cancelado

### Requirement: Consumo idempotente de BecaReactivada
El sistema MUST procesar BecaReactivada una sola vez por evento, MUST ignorar un evento con una versión de estado anterior a la ya registrada y MUST actualizar la información de la beca para que ya no figure como suspendida. (RNF de consistencia)

#### Scenario: Evento duplicado
- **GIVEN** un BecaReactivada ya procesado
- **WHEN** llega de nuevo
- **THEN** los desembolsos quedan igual y no se registran nuevos DesembolsoReanudado

#### Scenario: Evento fuera de orden
- **GIVEN** una beca cuya réplica ya refleja una revocación posterior
- **WHEN** llega un BecaReactivada con una versión de estado anterior
- **THEN** el sistema lo ignora

#### Scenario: Estado de la beca actualizado
- **GIVEN** una beca Suspendida con motivo y fecha de revisión en el servicio
- **WHEN** se procesa BecaReactivada
- **THEN** la beca figura Activa y la información de la suspensión deja de mostrarse

### Requirement: Notificación a finanzas y bitácora de la reanudación
El sistema MUST registrar en la bitácora DesembolsoReanudado y DesembolsoCancelado con la beca, la fecha y la hora, junto con el cambio, y MUST notificar al Administrador financiero los desembolsos reanudados solo si el cambio quedó guardado. (RN-03, HU-47)

#### Scenario: Notificación a finanzas
- **GIVEN** una beca con 2 desembolsos reanudados
- **WHEN** los cambios quedan guardados
- **THEN** el Administrador financiero recibe la lista de los 2 desembolsos reanudados

#### Scenario: Falla al registrar en la bitácora
- **GIVEN** una beca con desembolsos Detenidos
- **WHEN** el registro en la bitácora no puede guardarse
- **THEN** los desembolsos no cambian y el evento se reintenta

### Requirement: Periodo de reactivación verificable
Desembolsos MUST usar el periodo identificado en BecaReactivada y MUST esperar la aplicación causal de la suspensión conforme a HU-45.

#### Scenario: Evento de reactivación sin periodo válido
- **GIVEN** una beca suspendida con pagos Detenidos y una réplica con un periodo anterior
- **WHEN** llega BecaReactivada sin un periodo válido
- **THEN** el evento queda pendiente de corrección y los pagos permanecen Detenidos

#### Scenario: Reactivación antes de la suspensión
- **GIVEN** una réplica sin el predecesor financiero de la reactivación
- **WHEN** llega BecaReactivada
- **THEN** el emisor conserva el mensaje para reintentar sin adelantar la réplica ni cerrar revisiones
- **AND** tras la suspensión el reintento aplica el cambio una sola vez aunque se haya pospuesto la revisión

### Requirement: Reactivación autorizada y matrícula acreditada
Gestión MUST exigir Coordinador con segundo factor, alcance de programa, ausencia de conflicto, justificación y matrícula vigente verificada para reactivar una beca suspendida.

#### Scenario: CA-47.2 Evidencia de matrícula
- **GIVEN** una beca suspendida y una decisión autorizada
- **WHEN** el proveedor certifica la inscripción o la referencia coincide con la certificación de la beca y periodo vigentes
- **THEN** la beca queda Activa, la suspensión queda resuelta y se publica BecaReactivada por outbox

#### Scenario: CA-47.3 Estado final
- **GIVEN** una beca Revocada o Concluida
- **WHEN** se solicita reactivarla
- **THEN** se rechaza la transición sin emitir BecaReactivada

### Requirement: Liberación parcial por periodo cerrado
Programas MUST liberar una sola vez el importe pendiente cancelado del periodo indicado y conservar el cupo y los pagos realizados.

#### Scenario: Cancelación repetida o posterior al cierre
- **GIVEN** una reserva ya cerrada o una cancelación ya aplicada
- **WHEN** llega DesembolsoCancelado por PeriodoCerrado para el mismo desembolso
- **THEN** el disponible permanece sin cambios
