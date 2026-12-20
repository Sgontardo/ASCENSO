## ADDED Requirements

### Requirement: Bandeja de renovaciones por evaluar
El sistema MUST mostrar al Coordinador responsable cada solicitud de renovación con el becario, el periodo siguiente, el monto, si está reservado, el resultado de permanencia, el promedio frente al mínimo de renovación, el historial de la beca y el disponible del programa. MUST NOT mostrar casos de becarios con conflicto declarado. (RN-02)

#### Scenario: Solicitud completa
- **GIVEN** una solicitud pendiente con permanencia evaluada
- **WHEN** el Coordinador abre la bandeja
- **THEN** ve el becario, el monto, la reserva, el resultado de permanencia y el promedio frente al mínimo

### Requirement: Aprobar solo con cumplimiento, promedio y presupuesto
El sistema MUST aprobar una renovación solo si la evaluación de permanencia del periodo es Cumple, el promedio alcanza el mínimo de renovación del programa, el monto del siguiente periodo está reservado y no hay una consecuencia por incumplimiento pendiente. Al aprobar, MUST cambiar la solicitud a Aprobada y la beca a Renovada, MUST sumar un periodo cubierto, MUST fijar el monto aprobado del nuevo periodo y MUST registrar RenovacionAprobada y BecaRenovada. (RN-20, INV-BEC-08)

#### Scenario: CA-57.1 Aprobación
- **GIVEN** una solicitud con permanencia Cumple, promedio 16 frente a un mínimo de 15 y 675 reservados
- **WHEN** el Coordinador aprueba
- **THEN** la beca queda Renovada con un periodo cubierto más y monto aprobado de 675 para el nuevo periodo

#### Scenario: CA-57.5 Renovación sucesiva
- **GIVEN** una beca Renovada con una nueva solicitud que cumple
- **WHEN** se aprueba
- **THEN** sigue Renovada con un periodo cubierto más

#### Scenario: CA-57.3 Sin cumplimiento no se aprueba
- **GIVEN** una permanencia No cumple
- **WHEN** el Coordinador intenta aprobar
- **THEN** el sistema rechaza la acción y no cambia nada

#### Scenario: Promedio bajo el mínimo
- **GIVEN** una solicitud con promedio 13 frente a un mínimo de 15
- **WHEN** el Coordinador intenta aprobar
- **THEN** el sistema rechaza la acción

#### Scenario: Consecuencia pendiente
- **GIVEN** una propuesta de consecuencia sin decidir
- **WHEN** el Coordinador intenta aprobar
- **THEN** el sistema lo rechaza e indica que primero debe decidirse la consecuencia

### Requirement: Reserva de presupuesto pendiente
El sistema MUST reutilizar la reserva confirmada de la misma solicitud. Si falta, MUST reintentar cuando exista monto para reservar. Mientras el resultado esté pendiente, MUST informar que la reserva está en curso y MUST NOT aprobar hasta que se confirme. Si no hay presupuesto, MUST informar el disponible. (FA-2, INV-BEC-15)

#### Scenario: CA-57.4 Presupuesto
- **GIVEN** una solicitud sin reserva y un disponible menor al monto
- **WHEN** se intenta aprobar
- **THEN** no se aprueba y se informa el disponible

#### Scenario: Reserva en curso
- **GIVEN** una solicitud sin reserva efectiva
- **WHEN** el Coordinador intenta aprobar
- **THEN** el sistema vuelve a pedir la reserva e informa que está en curso
- **AND** al confirmarse la reserva el Coordinador puede aprobar

### Requirement: Rechazar con motivo
El sistema MUST exigir motivo para rechazar una solicitud; al rechazarla MUST cambiarla a Rechazada, MUST registrar RenovacionRechazada, MUST coordinar la liberación de la reserva que exista y recuperarla ante un fallo transitorio, y MUST notificar el motivo al Becario. La beca MUST conservar su estado y quedar encaminada a Concluida al terminar el periodo en curso (o, si ya terminó, en la siguiente ejecución de la conclusión de becas). (FA-1, FA-5, INV-BEC-09)

#### Scenario: CA-57.2 Rechazo académico
- **GIVEN** una solicitud con promedio 13 frente a un mínimo de 15 y 675 reservados
- **WHEN** el Coordinador la rechaza con motivo
- **THEN** la solicitud queda Rechazada y el comprometido baja 675
- **AND** la beca queda Concluida al terminar el periodo

#### Scenario: Rechazo sin motivo
- **GIVEN** una solicitud pendiente
- **WHEN** el Coordinador la rechaza sin motivo
- **THEN** el sistema no registra el rechazo

#### Scenario: Rechazo por falta de presupuesto
- **GIVEN** un programa sin disponible
- **WHEN** el Coordinador rechaza con el motivo "sin presupuesto disponible en el programa"
- **THEN** la solicitud queda Rechazada sin afectar el registro académico del becario

### Requirement: Solicitud en espera del reporte
Si el reporte académico del periodo aún no fue evaluado, la solicitud MUST aparecer "en espera del reporte académico" y MUST NOT admitir decisión. (FA-4)

#### Scenario: Reporte sin evaluar
- **GIVEN** una solicitud cuyo reporte no fue evaluado
- **WHEN** el Coordinador intenta decidir
- **THEN** el sistema no lo permite

### Requirement: Cambio de periodo sin interrupción
Cambiar el periodo actual MUST NOT interrumpir la solicitud ni cambiar el estado de la beca hasta la decisión. (RN-24)

#### Scenario: CA-57.6 Sin interrupción
- **GIVEN** una solicitud pendiente
- **WHEN** cambia el periodo actual
- **THEN** la beca conserva su estado hasta la decisión

### Requirement: Autorización y concurrencia en la evaluación de renovaciones
El sistema MUST permitir decidir solo al Coordinador responsable del programa con verificación en dos pasos y sin conflicto declarado con el becario. Dos decisiones simultáneas sobre la misma beca MUST serializarse y la segunda MUST rechazarse si el estado ya cambió. (RD-23, RN-02, INV-BEC-01)

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador sin asignación al programa
- **WHEN** intenta aprobar o rechazar
- **THEN** el sistema le niega el acceso

#### Scenario: Aprobar mientras se revoca la beca
- **GIVEN** una beca que se revoca al mismo tiempo que se aprueba su renovación
- **WHEN** ambas operaciones se procesan
- **THEN** solo una prospera y la otra se rechaza porque el estado ya cambió

### Requirement: Bitácora y notificación de la decisión
Cada decisión MUST quedar en la bitácora con el actor, la beca, el periodo, la justificación o el motivo, la fecha y la hora mediante RenovacionAprobada, BecaRenovada o RenovacionRechazada, guardada junto con el cambio. Los registros MUST NOT poder editarse ni eliminarse. El sistema MUST notificar al Becario el resultado y, al aprobar, al Administrador financiero que puede programar los desembolsos; una falla al notificar MUST NOT revertir la decisión. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** una renovación aprobada
- **WHEN** se guarda
- **THEN** la bitácora contiene RenovacionAprobada y BecaRenovada con el Coordinador, la beca, el periodo, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** una decisión registrada
- **WHEN** falla el envío de la notificación
- **THEN** la decisión queda guardada y la notificación se reintenta
