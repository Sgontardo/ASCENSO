## ADDED Requirements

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