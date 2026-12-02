# desembolsos Specification

## Purpose

TBD - created by archiving change hu40-registro-de-datos-de-pago. Update Purpose after archive.

## Requirements

### Requirement: Registro de los datos de pago del becario
El sistema MUST permitir al Becario con una beca Otorgada o Activa registrar sus datos de pago (banco, tipo de cuenta, número de cuenta, y nombre e identificación del titular) solo cuando estén completos y el número de cuenta tenga la longitud y el formato del banco. MUST guardar el número de cuenta de forma protegida y MUST mostrarlo solo con sus últimos 4 dígitos. (RF-19, RF-20, HU-40)

#### Scenario: CA-40.1 Registro válido
- **GIVEN** una beca Activa sin datos de pago registrados
- **WHEN** el Becario registra banco, tipo de cuenta, una cuenta de 20 dígitos y titular
- **THEN** los datos quedan guardados de forma protegida y se muestran como "•••• 1234"
- **AND** se registra DatosDePagoRegistrados

#### Scenario: FA-1 Datos incompletos
- **GIVEN** un Becario con una beca Activa
- **WHEN** envía los datos sin el banco, el tipo de cuenta, el número o el titular
- **THEN** el sistema rechaza el registro y señala el campo faltante

#### Scenario: CA-40.2 Formato inválido
- **GIVEN** un banco que exige cuentas de 20 dígitos
- **WHEN** el Becario registra una cuenta de 15 dígitos
- **THEN** el sistema rechaza el registro y señala el número de cuenta

#### Scenario: Beca que aún no permite registrar
- **GIVEN** un Becario cuya beca está Suspendida, Concluida o Revocada
- **WHEN** intenta registrar sus datos de pago
- **THEN** el sistema rechaza el registro e informa el estado de la beca

### Requirement: Un solo registro de datos de pago por becario
El sistema MUST permitir registrar los datos de pago una sola vez por becario. Un segundo intento por esta vía MUST rechazarse y el sistema MUST ofrecer la modificación con código de un solo uso. (HU-40 FA-3, INV-PAG-01)

#### Scenario: CA-40.3 Un solo registro
- **GIVEN** un Becario con datos de pago ya registrados
- **WHEN** intenta registrar otros por esta vía
- **THEN** el sistema no lo permite y le ofrece la modificación con código de un solo uso

#### Scenario: Registros simultáneos
- **GIVEN** un Becario sin datos de pago
- **WHEN** envía dos solicitudes de registro al mismo tiempo
- **THEN** solo una queda guardada y la otra recibe el rechazo de registro duplicado

### Requirement: Titular distinto del becario
Si el titular de la cuenta no es el becario, el sistema MUST pedir la confirmación expresa de que la cuenta pertenece a un tercero y MUST registrar esa confirmación junto con los datos. (HU-40 FA-2, INV-PAG-03)

#### Scenario: FA-2 Titular distinto sin confirmación
- **GIVEN** un titular cuya identificación no coincide con la del Becario
- **WHEN** el Becario registra los datos sin confirmar que la cuenta es de un tercero
- **THEN** el sistema no los guarda y pide la confirmación expresa

#### Scenario: Titular distinto con confirmación
- **GIVEN** un titular cuya identificación no coincide con la del Becario
- **WHEN** el Becario registra los datos y confirma que la cuenta es de un tercero
- **THEN** los datos quedan guardados con la confirmación registrada

### Requirement: Confidencialidad del número de cuenta
El número de cuenta completo MUST NOT mostrarse a Coordinadores ni a Miembros del comité, y MUST NOT aparecer en eventos, bitácora ni registros técnicos. El Becario MUST ver solo la versión enmascarada. (CA-40.4, INV-PAG-06, RNF de protección de datos personales)

#### Scenario: CA-40.4 Acceso protegido
- **GIVEN** datos de pago registrados
- **WHEN** un Coordinador o un Miembro del comité consulta los datos de pago del becario
- **THEN** el sistema le niega el acceso al número de cuenta

#### Scenario: El Becario ve solo la máscara
- **GIVEN** un Becario con datos de pago registrados
- **WHEN** consulta sus datos de pago
- **THEN** ve el banco, el tipo de cuenta, el titular y el número como "•••• 1234"

#### Scenario: Eventos y bitácora sin el número completo
- **GIVEN** un registro de datos de pago exitoso
- **WHEN** se revisan la bitácora y el mensaje publicado
- **THEN** solo contienen los últimos 4 dígitos de la cuenta

### Requirement: Acceso del Becario únicamente a sus propios datos
El sistema MUST permitir registrar y consultar datos de pago solo al Becario titular de la beca, y MUST negar el acceso en cualquier otro caso a partir del token de la sesión, sin modificar nada. (RNF de confidencialidad)

#### Scenario: Consulta de datos ajenos
- **GIVEN** un Becario autenticado
- **WHEN** consulta sus datos de pago
- **THEN** solo obtiene los datos asociados al becario de su propio token y nunca los de otro becario

### Requirement: Bitácora y notificación del registro
Cada registro de datos de pago MUST quedar en la bitácora con el actor, el becario, los últimos 4 dígitos, la fecha y la hora, mediante DatosDePagoRegistrados. El registro MUST guardarse junto con el cambio: si no puede registrarse, el cambio MUST NOT confirmarse. Los registros MUST NOT poder editarse ni eliminarse. El sistema MUST notificar al Administrador financiero solo si el registro quedó guardado, y una falla al notificar MUST NOT revertirlo. (RN-03, HU-40 Bitácora y Notificación)

#### Scenario: Registro en bitácora
- **GIVEN** un Becario que registra sus datos de pago
- **WHEN** el registro se guarda
- **THEN** la bitácora contiene DatosDePagoRegistrados con el Becario, los últimos 4 dígitos, la fecha y la hora

#### Scenario: Falla al registrar en bitácora
- **GIVEN** un Becario que registra sus datos de pago
- **WHEN** el registro en la bitácora no puede guardarse
- **THEN** los datos de pago no quedan guardados y la operación informa el error

#### Scenario: Registro no editable
- **GIVEN** un registro DatosDePagoRegistrados en la bitácora
- **WHEN** alguien intenta modificarlo o eliminarlo
- **THEN** el sistema lo rechaza y el registro se conserva sin cambios

#### Scenario: Cambio rechazado no deja rastro
- **GIVEN** un registro que el sistema rechaza por formato inválido
- **WHEN** termina la operación
- **THEN** no hay fila de bitácora ni notificación

#### Scenario: Falla de la notificación
- **GIVEN** un Becario que registra sus datos de pago
- **WHEN** el envío de la notificación al Administrador financiero falla
- **THEN** los datos quedan guardados y la notificación se reintenta

### Requirement: Modificación de los datos de pago con código de un solo uso
El sistema MUST guardar nuevos datos de pago solo después de validar un código de un solo uso enviado a quien hace el cambio; si el código no se valida, MUST conservar los datos anteriores; y MUST notificar el cambio al correo registrado del becario. Al modificar, MUST conservar los datos anteriores en el historial. (RN-11, HU-41, INV-PAG-04, INV-PAG-05)

#### Scenario: CA-41.1 Cambio válido
- **GIVEN** un Becario con datos de pago vigentes terminados en 1234
- **WHEN** ingresa datos nuevos con una cuenta terminada en 9876 y un código válido
- **THEN** la cuenta vigente termina en 9876 y la anterior queda en el historial
- **AND** el Becario recibe el aviso en su correo registrado
- **AND** se registra DatosDePagoModificados con los últimos 4 dígitos de la cuenta anterior y de la nueva

#### Scenario: CA-41.2 Sin código no hay cambio
- **GIVEN** un Becario con datos vigentes terminados en 1234
- **WHEN** ingresa un código incorrecto 3 veces
- **THEN** el código se invalida y los datos vigentes siguen terminando en 1234
- **AND** se registra VerificacionFallida

#### Scenario: FA-2 Código incorrecto antes del límite
- **GIVEN** un código enviado y vigente
- **WHEN** el Becario ingresa un código incorrecto antes de agotar sus intentos
- **THEN** el sistema lo rechaza e informa los intentos restantes
- **AND** puede volver a ingresar el código

#### Scenario: Historial de modificaciones
- **GIVEN** un Becario que modificó sus datos de pago dos veces
- **WHEN** se consulta el historial de sus datos de pago
- **THEN** contiene las dos cuentas anteriores y la vigente, mostrando solo los últimos 4 dígitos

### Requirement: Validación de los datos nuevos antes de enviar el código
El sistema MUST validar que los datos nuevos estén completos y con formato correcto antes de enviar el código; si no lo están, MUST NOT enviarlo. (HU-41 FA-1)

#### Scenario: FA-1 Formato inválido
- **GIVEN** un Becario que modifica sus datos de pago
- **WHEN** ingresa una cuenta con un formato inválido para el banco
- **THEN** el sistema no envía el código y señala el campo

### Requirement: Vigencia, intentos y uso único del código
El código MUST vencer a los 5 minutos de su envío, MUST invalidarse tras 3 intentos incorrectos y MUST poder usarse una sola vez, solo para la operación y por el actor para los que se envió. (HU-41 FA-3, parámetros de OTP de las convenciones)

#### Scenario: CA-41.3 Código vencido
- **GIVEN** un código enviado hace 6 minutos con vigencia de 5
- **WHEN** el Becario lo ingresa
- **THEN** el sistema lo rechaza y los datos vigentes no cambian

#### Scenario: CA-41.4 Un código, una operación
- **GIVEN** un código ya usado para un cambio
- **WHEN** se intenta reutilizar
- **THEN** el sistema lo rechaza

#### Scenario: FA-3 Código vencido o intentos agotados
- **GIVEN** un código vencido o con los intentos agotados
- **WHEN** el Becario lo ingresa
- **THEN** el sistema lo invalida, conserva los datos anteriores y registra VerificacionFallida
- **AND** el Becario puede reiniciar la modificación desde el principio

#### Scenario: Código de otra operación o de otro actor
- **GIVEN** un código emitido para otra operación, para otros datos o para otro actor
- **WHEN** se ingresa para esta modificación
- **THEN** el sistema lo rechaza y los datos vigentes no cambian

### Requirement: Modificación por el Administrador financiero
El Administrador financiero, con sesión con verificación en dos pasos, MUST poder modificar los datos de pago de un becario con su propio código de un solo uso, que MUST enviarse a él; el becario MUST recibir igualmente el aviso. (HU-41 FA-4, D-12)

#### Scenario: CA-41.5 Cambio por finanzas
- **GIVEN** un Administrador financiero que modifica los datos de un becario
- **WHEN** ingresa su propio código válido
- **THEN** el cambio se guarda
- **AND** el Becario recibe el aviso en su correo registrado

#### Scenario: Rol sin permiso
- **GIVEN** un Coordinador o un Miembro del comité
- **WHEN** intenta modificar los datos de pago de un becario
- **THEN** se le niega el acceso y los datos no cambian

#### Scenario: Administrador financiero sin verificación en dos pasos
- **GIVEN** un Administrador financiero con una sesión iniciada sin verificación en dos pasos
- **WHEN** intenta modificar los datos de pago de un becario
- **THEN** se le niega el acceso

### Requirement: Bitácora de la modificación
La bitácora MUST contener CodigoDeVerificacionEnviado por cada código enviado, VerificacionFallida por cada código que no se valida y DatosDePagoModificados por cada cambio, con el actor, el becario, la fecha y la hora, y solo los últimos 4 dígitos de las cuentas. DatosDePagoModificados MUST guardarse junto con el cambio; VerificacionFallida MUST registrarse aunque la operación se rechace. (RN-03, HU-41 Bitácora)

#### Scenario: Registro del cambio
- **GIVEN** un Becario que modifica sus datos con un código válido
- **WHEN** el cambio se guarda
- **THEN** la bitácora contiene CodigoDeVerificacionEnviado y DatosDePagoModificados con el actor, el Becario, la fecha y la hora

#### Scenario: Verificación fallida queda registrada
- **GIVEN** un Becario que agota los intentos del código
- **WHEN** se rechaza la modificación
- **THEN** la bitácora conserva VerificacionFallida aunque el cambio no se haya guardado

#### Scenario: Falla al registrar el cambio en la bitácora
- **GIVEN** un Becario con un código válido
- **WHEN** el registro de DatosDePagoModificados en la bitácora no puede guardarse
- **THEN** los datos vigentes no cambian y la operación informa el error

### Requirement: Aviso al becario tras la modificación
El aviso al becario MUST enviarse solo si el cambio quedó guardado, y una falla al enviarlo MUST NOT revertir el cambio. (HU-41 Bitácora)

#### Scenario: Falla del aviso
- **GIVEN** un cambio de datos de pago guardado
- **WHEN** el envío del aviso al correo del Becario falla
- **THEN** el cambio se conserva y el aviso se reintenta
