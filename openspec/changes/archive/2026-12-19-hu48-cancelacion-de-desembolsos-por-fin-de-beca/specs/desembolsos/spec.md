## ADDED Requirements

### Requirement: Cancelación de los desembolsos de una beca revocada o concluida
Cuando una beca se revoca o concluye, el sistema MUST cambiar a Cancelado todos sus desembolsos Programados y Detenidos, MUST conservar los Pagados como desembolsados y MUST publicar DesembolsoCancelado por cada desembolso cancelado para trazabilidad y avisos. Programas MUST liberar el saldo pendiente por el evento de fin de beca. (RF-22, HU-48, HU-58, INV-CAL-12)

#### Scenario: CA-48.1 Revocación (lado financiero)
- **GIVEN** una beca Activa con 1.200 aprobados, 600 pagados y 2 desembolsos Programados de 300
- **WHEN** el sistema recibe BecaRevocada
- **THEN** los 2 desembolsos quedan Cancelados
- **AND** se publica DesembolsoCancelado por cada uno y Programas reduce el comprometido en 600 una sola vez al aplicar BecaRevocada
- **AND** los 600 pagados siguen como desembolsados

#### Scenario: Desembolsos Detenidos
- **GIVEN** una beca Suspendida con un desembolso Detenido
- **WHEN** el sistema recibe BecaRevocada
- **THEN** el desembolso Detenido queda Cancelado

#### Scenario: CA-48.7 Beca Otorgada
- **GIVEN** una beca Otorgada sin desembolsos
- **WHEN** el sistema recibe BecaRevocada
- **THEN** no hay desembolsos que cancelar y el estado de la beca se actualiza en el servicio

#### Scenario: Beca concluida
- **GIVEN** una beca con un Pagado y un Programado del periodo que terminó
- **WHEN** el sistema recibe BecaConcluida
- **THEN** el Programado queda Cancelado y el Pagado se conserva

#### Scenario: Fallidos y Devueltos sin resolver
- **GIVEN** una beca con un desembolso Devuelto sin resolver
- **WHEN** el sistema recibe BecaRevocada
- **THEN** el Devuelto se cancela y se publica DesembolsoCancelado

### Requirement: Detección de pagos posteriores al cambio de estado
Si, al procesar un cambio de estado de la beca (suspensión, revocación o conclusión), el sistema encuentra desembolsos confirmados como Pagados después del instante de ese cambio, MUST registrar PagoPosteriorAlCambioDeEstado por cada uno y MUST alertar al Administrador financiero para su conciliación, sin revertir los pagos. (RD-13, HU-48 FA-4)

#### Scenario: Pago confirmado después de la revocación
- **GIVEN** una beca revocada en el instante T y un desembolso confirmado Pagado en T + 2 segundos
- **WHEN** el sistema procesa BecaRevocada
- **THEN** registra PagoPosteriorAlCambioDeEstado y alerta al Administrador financiero
- **AND** el desembolso permanece Pagado

#### Scenario: Pago confirmado antes de la revocación
- **GIVEN** una beca revocada en el instante T y un desembolso confirmado Pagado en T − 2 segundos
- **WHEN** el sistema procesa BecaRevocada
- **THEN** no hay alerta de conciliación y el desembolso permanece Pagado

### Requirement: Consumo idempotente de BecaRevocada y BecaConcluida
El sistema MUST procesar cada evento una sola vez, MUST ignorar un evento con una versión de estado anterior a la ya registrada y MUST tratar Revocada y Concluida como estados finales en el servicio. (RNF de consistencia, RN-19)

#### Scenario: Evento duplicado
- **GIVEN** un BecaRevocada ya procesado
- **WHEN** llega de nuevo
- **THEN** no se publican nuevos DesembolsoCancelado ni cambia nada

#### Scenario: Estado final
- **GIVEN** una beca Revocada en el servicio
- **WHEN** llega un evento de reactivación o renovación de esa beca
- **THEN** el sistema lo ignora y la beca permanece Revocada

### Requirement: Notificación a finanzas y bitácora de la cancelación
El sistema MUST registrar en la bitácora DesembolsoCancelado con la beca, la causa, la fecha y la hora, junto con el cambio, y MUST notificar al Administrador financiero los desembolsos cancelados solo si el cambio quedó guardado. (RN-03, HU-48)

#### Scenario: Notificación a finanzas
- **GIVEN** una beca con 2 desembolsos cancelados
- **WHEN** los cambios quedan guardados
- **THEN** el Administrador financiero recibe la lista de los 2 desembolsos cancelados

#### Scenario: Falla al registrar en la bitácora
- **GIVEN** una beca con desembolsos Programados
- **WHEN** el registro en la bitácora no puede guardarse
- **THEN** los desembolsos no cambian y el evento se reintenta

### Requirement: Liberación de la reserva por fin de beca
Programas MUST cerrar el saldo pendiente al aplicar BecaRevocada o BecaConcluida y MUST preservar los pagos. DesembolsoCancelado por revocación o conclusión no genera otra liberación. Ante una cancelación parcial por PeriodoCerrado, el total liberado MUST ser el mismo en cualquier orden de entrega con el evento terminal.

#### Scenario: Entrega invertida entre liberación parcial y cierre
- **GIVEN** una reserva con 600 de saldo pendiente, de los cuales 200 corresponden a una cancelación por PeriodoCerrado
- **WHEN** Programas procesa la cancelación y una revocación en cualquiera de los dos órdenes, con entregas duplicadas
- **THEN** libera 600 en total, conserva los importes desembolsados y libera el cupo una sola vez
