## ADDED Requirements

### Requirement: Confirmación de un desembolso con código de un solo uso
El sistema MUST cambiar un desembolso de Programado a Pagado solo con un código de un solo uso válido, si la beca está Activa o Renovada en ese instante y si el monto no supera el programado; y MUST publicar DesembolsoPagado en la misma operación para que el programa traslade el monto de comprometido a desembolsado. (RF-20, RN-11, HU-43)

#### Scenario: CA-43.1 Confirmación exitosa
- **GIVEN** un desembolso Programado de 300 con la beca Activa
- **WHEN** el Administrador financiero registra datos completos e ingresa un código válido
- **THEN** el desembolso queda Pagado
- **AND** se publica DesembolsoPagado con el monto, la referencia y el destinatario para que el programa baje 300 del comprometido y suba 300 en desembolsado

#### Scenario: CA-41.6 Pagos posteriores a un cambio de datos
- **GIVEN** un desembolso Programado y un cambio posterior de los datos de pago del Becario
- **WHEN** el Administrador financiero lo confirma
- **THEN** el pago se registra contra los datos de pago vigentes

### Requirement: Validación de los datos del pago
Antes de enviar el código, el sistema MUST validar que los datos estén completos, que la fecha de pago no sea futura y que el monto pagado no supere el programado. (HU-43 FA-1, FA-2)

#### Scenario: FA-1 Datos incompletos
- **GIVEN** un desembolso Programado
- **WHEN** el Administrador financiero omite la referencia, el método o el destinatario
- **THEN** el sistema señala los campos y no envía el código

#### Scenario: CA-43.2 Monto excedido
- **GIVEN** un desembolso programado de 300
- **WHEN** el Administrador financiero confirma con 350
- **THEN** el sistema lo rechaza y el desembolso sigue Programado

#### Scenario: Fecha de pago futura
- **GIVEN** una fecha de pago posterior al día de hoy
- **WHEN** el Administrador financiero confirma
- **THEN** el sistema lo rechaza

### Requirement: Pago parcial
Si el monto pagado es menor al programado, el sistema MUST pedir confirmar que la diferencia quedará como un desembolso nuevo Programado con la misma fecha, y MUST crearlo en la misma operación. (HU-43 FA-3, INV-CAL-05)

#### Scenario: CA-43.6 Pago parcial
- **GIVEN** un desembolso programado de 300
- **WHEN** se confirma un pago de 200
- **THEN** queda un Pagado de 200 y un Programado nuevo de 100 con la misma fecha y referencia al original

### Requirement: La beca debe estar Activa o Renovada al confirmar
El sistema MUST verificar el estado de la beca en Seguimiento después de validar el código y antes de confirmar; si no puede verificarlo, MUST rechazar el pago. Si la beca no está Activa ni Renovada, MUST NOT confirmar e MUST informar el estado y el motivo. (RD-13, HU-43 FA-4)

#### Scenario: CA-43.3 Revocación concurrente
- **GIVEN** una beca que pasa a Revocada mientras el Administrador financiero ingresa el código
- **WHEN** valida el código
- **THEN** el pago no se confirma e informa el estado de la beca

#### Scenario: Beca suspendida
- **GIVEN** una beca Suspendida
- **WHEN** el Administrador financiero intenta confirmar uno de sus desembolsos
- **THEN** el sistema no lo confirma e informa que la beca está suspendida

#### Scenario: Seguimiento no responde
- **GIVEN** que el servicio de Seguimiento no responde
- **WHEN** el Administrador financiero intenta confirmar un desembolso
- **THEN** el sistema rechaza el pago, informa que no pudo verificar el estado de la beca y el desembolso sigue Programado

#### Scenario: Pago posterior a un cambio de estado
- **GIVEN** un desembolso confirmado cuya beca había cambiado a Revocada o Suspendida antes de ese instante
- **WHEN** el sistema recibe el evento del cambio de estado
- **THEN** registra PagoPosteriorAlCambioDeEstado y alerta al Administrador financiero para su conciliación

### Requirement: Código de verificación
El código MUST ser de un solo uso, vencer a los 5 minutos y invalidarse tras 3 intentos incorrectos; si el código no se valida, el desembolso MUST seguir Programado. (RN-11, HU-43 FA-5, FA-6)

#### Scenario: CA-43.4 Código vencido o intentos agotados
- **GIVEN** un código vencido o con los intentos agotados
- **WHEN** el Administrador financiero lo ingresa
- **THEN** el sistema lo rechaza, el desembolso sigue Programado y queda un evento de verificación fallida

#### Scenario: FA-5 Código incorrecto
- **GIVEN** un código vigente
- **WHEN** el Administrador financiero ingresa uno incorrecto
- **THEN** el sistema lo rechaza e informa los intentos restantes

#### Scenario: FA-6 Reiniciar la confirmación
- **GIVEN** un código invalidado
- **WHEN** el Administrador financiero vuelve a elegir Confirmar pago
- **THEN** el sistema envía un código nuevo

### Requirement: Doble confirmación
Dos confirmaciones simultáneas del mismo desembolso MUST producir un solo efecto. (HU-43 FA-7, INV-CAL-06)

#### Scenario: CA-43.5 Doble confirmación
- **GIVEN** dos Administradores financieros que confirman el mismo desembolso a la vez
- **WHEN** ambos validan su código
- **THEN** solo una confirmación tiene efecto y la otra informa que el desembolso ya no está Programado

### Requirement: Notificación al Becario y bitácora de la confirmación
El sistema MUST registrar en la bitácora DesembolsoPagado (usuario, fecha y hora, monto, referencia y destinatario) junto con el cambio, y MUST notificar al Becario "Desembolso realizado" solo si quedó guardado. Los registros MUST NOT poder editarse ni eliminarse, y una falla al notificar MUST NOT revertir el pago. (RN-03, RF-29, HU-43)

#### Scenario: CA-43.7 Bitácora inmutable
- **GIVEN** una confirmación registrada en la bitácora
- **WHEN** cualquier usuario intenta editarla o borrarla
- **THEN** el sistema no lo permite

#### Scenario: Notificación al Becario
- **GIVEN** un desembolso confirmado
- **WHEN** queda guardado
- **THEN** el Becario recibe la notificación "Desembolso realizado"

#### Scenario: Confirmación rechazada no deja rastro
- **GIVEN** una confirmación que el sistema rechaza
- **WHEN** termina la operación
- **THEN** no hay fila de DesembolsoPagado ni notificación

### Requirement: Acceso del Administrador financiero para confirmar desembolsos
Solo el Administrador financiero, con sesión con verificación en dos pasos, MUST poder confirmar desembolsos; el servidor MUST verificarlo en cada operación a partir del token. (RN-12)

#### Scenario: Sesión sin permiso
- **GIVEN** un Becario, un Coordinador, o un Administrador financiero sin verificación en dos pasos
- **WHEN** intenta confirmar un desembolso
- **THEN** se le niega el acceso y el desembolso no cambia