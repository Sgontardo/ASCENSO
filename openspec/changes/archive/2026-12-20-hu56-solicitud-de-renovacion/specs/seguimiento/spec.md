## ADDED Requirements

### Requirement: Solicitud de renovación dentro de la ventana
El sistema MUST aceptar la solicitud de renovación solo dentro de la ventana de renovación, medida con la hora del servidor, para becas Activas o Renovadas cuyos periodos cubiertos sean menos que la duración del programa. MUST registrar la solicitud "Pendiente de evaluación" ligada a la beca y al periodo siguiente, MUST registrar RenovacionSolicitada y MUST notificar al Coordinador. (RF-26, RN-14, RD-18, INV-BEC-07)

#### Scenario: CA-56.1 Solicitud válida
- **GIVEN** una beca Activa de 4 periodos que cubrió 1, con ventana abierta
- **WHEN** el Becario solicita la renovación
- **THEN** queda una solicitud Pendiente de evaluación para el periodo siguiente
- **AND** se solicita la reserva del monto y el Coordinador es notificado

#### Scenario: CA-56.2 Fuera de ventana
- **GIVEN** una ventana que cerró el 2026-12-15
- **WHEN** el Becario solicita el 2026-12-16
- **THEN** el sistema la rechaza e informa las fechas de la ventana

#### Scenario: CA-56.4 Desde Renovada
- **GIVEN** una beca Renovada con periodos disponibles
- **WHEN** solicita dentro de la ventana
- **THEN** se registra la solicitud

### Requirement: Duración cumplida y beca suspendida
El sistema MUST NOT ofrecer la renovación de una beca cuyos periodos cubiertos igualan su duración, ni de una beca Suspendida, Otorgada, Concluida o Revocada, e MUST informar el motivo. (FA-2, FA-3, RD-18)

#### Scenario: CA-56.3 Duración cumplida
- **GIVEN** una beca de 4 periodos que ya cubrió 4
- **WHEN** el Becario intenta solicitar
- **THEN** no se ofrece la renovación y se informa que la beca termina con este periodo

#### Scenario: Beca suspendida
- **GIVEN** una beca Suspendida
- **WHEN** el Becario intenta solicitar
- **THEN** el sistema indica que primero debe resolverse la suspensión

### Requirement: Una sola solicitud por periodo siguiente
El sistema MUST NOT registrar una segunda solicitud para el mismo periodo siguiente: MUST mostrar la existente. Dos solicitudes simultáneas MUST resultar en una sola. (FA-6)

#### Scenario: Solicitud duplicada
- **GIVEN** una solicitud existente para el periodo siguiente
- **WHEN** el Becario solicita de nuevo
- **THEN** el sistema muestra la existente y no crea otra

#### Scenario: Solicitudes simultáneas
- **GIVEN** un Becario que envía dos solicitudes al mismo tiempo
- **WHEN** ambas se procesan
- **THEN** solo una queda registrada

### Requirement: Reserva del presupuesto del siguiente periodo
Al registrar la solicitud, el sistema MUST pedir a Programas la reserva del siguiente periodo. MUST contarla como efectiva solo con confirmación. Ante rechazo por falta de presupuesto, MUST conservar la solicitud sin reserva y avisar al Coordinador. Ante un resultado desconocido, MUST conservar la solicitud y recuperar el resultado sin duplicar el presupuesto comprometido. (RN-05, FA-4, INV-BEC-15)

#### Scenario: Reserva obtenida
- **GIVEN** una solicitud con reserva pedida
- **WHEN** se confirma la reserva del presupuesto
- **THEN** la solicitud queda con presupuesto reservado

#### Scenario: CA-56.5 Sin presupuesto
- **GIVEN** un programa sin presupuesto disponible
- **WHEN** el Becario solicita la renovación
- **THEN** la solicitud se registra marcada "sin presupuesto reservado" y el Coordinador es advertido

#### Scenario: Respuesta de reserva repetida
- **GIVEN** una solicitud cuya reserva ya fue registrada
- **WHEN** llega otra vez la misma respuesta
- **THEN** no cambia nada

#### Scenario: Resultado desconocido de la reserva
- **GIVEN** una renovación registrada con un intento de reserva sin respuesta concluyente
- **WHEN** el sistema recupera o reintenta ese intento
- **THEN** conserva la solicitud y no duplica el presupuesto comprometido
- **AND** solo muestra reserva efectiva si Programas confirma el resultado

### Requirement: Costo del siguiente periodo no disponible
Si no existe el costo de matrícula del siguiente periodo, el sistema MUST registrar la solicitud con el monto pendiente de calcular y sin reserva, y MUST alertar a la Dirección. (FA-5)

#### Scenario: Falta el costo de matrícula
- **GIVEN** un programa sin costo de matrícula para el siguiente periodo
- **WHEN** el Becario solicita la renovación
- **THEN** la solicitud queda con el monto pendiente de calcular y la Dirección recibe la alerta

### Requirement: Acceso del Becario únicamente a su renovación
El sistema MUST permitir solicitar y consultar la renovación solo al Becario titular, a partir de su sesión, y MUST negar cualquier otro acceso sin modificar nada. (RD-23)

#### Scenario: Beca de otro becario
- **GIVEN** un Becario autenticado
- **WHEN** intenta solicitar la renovación de la beca de otro becario
- **THEN** el sistema le niega el acceso

### Requirement: Bitácora y notificación de la solicitud
Cada solicitud y cada resultado de reserva MUST quedar en la bitácora con la beca, el periodo, la fecha y la hora mediante RenovacionSolicitada, PresupuestoReservado o ReservaDePresupuestoRechazada, guardados junto con el cambio. Los registros MUST NOT poder editarse ni eliminarse. El sistema MUST confirmar al Becario y notificar al Coordinador; una falla al notificar MUST NOT revertir la solicitud. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** una solicitud válida
- **WHEN** se guarda
- **THEN** la bitácora contiene RenovacionSolicitada con el Becario, la beca, el periodo, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** una solicitud registrada
- **WHEN** falla el envío al Coordinador
- **THEN** la solicitud queda guardada y la notificación se reintenta

### Requirement: Ventana de renovación recibida por evento
Al abrirse la ventana de renovación de un programa y periodo, el sistema MUST guardarla y MUST usarla para validar las solicitudes. Recibir la misma ventana más de una vez MUST NOT duplicarla. (RN-14)

#### Scenario: Ventana recibida
- **GIVEN** la apertura de la ventana de un programa y un periodo
- **WHEN** el sistema la recibe
- **THEN** las solicitudes de ese programa se validan contra esa ventana

#### Scenario: Ventana repetida
- **GIVEN** una ventana ya guardada
- **WHEN** llega otra vez
- **THEN** no se duplica
