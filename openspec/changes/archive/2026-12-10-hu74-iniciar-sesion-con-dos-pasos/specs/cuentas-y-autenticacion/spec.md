## ADDED Requirements

### Requirement: Segundo factor obligatorio para el personal
El sistema MUST exigir, en cada inicio de sesión de un usuario Coordinador, Miembro del comité (interno o externo), Administrador financiero, Dirección o de cualquier tipo interno, un código válido y vigente de su aplicación autenticadora después de la contraseña. Al validarlo, MUST abrir la sesión marcada como verificada en dos pasos y registrar SesionIniciadaConDosPasos. A Postulantes y Becarios MUST NOT pedirles segundo factor. (RN-12, HU-74 pasos 1 a 5, FA-5, CA-74.2, CA-74.5)

#### Scenario: CA-74.2 Comité externo
- **GIVEN** un Miembro del comité externo a la Fundación con contraseña correcta
- **WHEN** inicia sesión
- **THEN** el sistema le exige el segundo factor antes de abrir la sesión

#### Scenario: Código correcto
- **GIVEN** una Coordinadora con contraseña correcta
- **WHEN** ingresa un código válido de su aplicación autenticadora
- **THEN** la sesión queda verificada en dos pasos
- **AND** se registra SesionIniciadaConDosPasos

#### Scenario: CA-74.5 Postulante
- **GIVEN** un Postulante con contraseña correcta
- **WHEN** inicia sesión
- **THEN** el sistema no le pide segundo factor

### Requirement: Sesión sin segundo factor no opera
El sistema MUST negar toda operación de los roles que exigen segundo factor a una sesión que no lo completó, también si se entra por URL o se llama directamente al servidor, y MUST llevar al usuario a la verificación. (RD-23, HU-74 FA-3, CA-74.1, CA-74.4)

#### Scenario: CA-74.1 Sin segundo factor en finanzas
- **GIVEN** un Administrador financiero con contraseña correcta que no ingresó el segundo factor
- **WHEN** intenta abrir una pantalla financiera
- **THEN** no accede y se le lleva a la verificación

#### Scenario: CA-74.4 Llamada directa al servidor
- **GIVEN** una sesión de Coordinador sin segundo factor
- **WHEN** se llama directamente a la operación de revocar una beca
- **THEN** el servidor la rechaza

### Requirement: Configuración del segundo factor en el primer ingreso
Si un usuario que lo requiere aún no configuró su segundo factor, el sistema MUST mostrarle cómo vincular su aplicación autenticadora y MUST pedirle confirmar un código antes de continuar; al confirmarlo MUST registrar SegundoFactorConfigurado. (HU-74 FA-1)

#### Scenario: FA-1 Primer ingreso
- **GIVEN** un Coordinador recién creado sin segundo factor configurado
- **WHEN** inicia sesión con su contraseña
- **THEN** el sistema le muestra el código para vincular su aplicación y le pide confirmar un código
- **AND** al confirmarlo abre la sesión verificada y registra SegundoFactorConfigurado

### Requirement: Bloqueo por códigos inválidos
Ante un código incorrecto o vencido, el sistema MUST rechazarlo y pedir otro. Tras 5 códigos fallidos (configurable), MUST bloquear el inicio de sesión 15 minutos, registrar VerificacionEnDosPasosFallida y avisar al usuario. (HU-74 FA-2, CA-74.3)

#### Scenario: Código vencido
- **GIVEN** una Directora con contraseña correcta
- **WHEN** ingresa un código ya vencido
- **THEN** el sistema lo rechaza y le pide otro

#### Scenario: CA-74.3 Cinco códigos incorrectos
- **GIVEN** una Directora con contraseña correcta
- **WHEN** ingresa 5 códigos incorrectos
- **THEN** el inicio de sesión queda bloqueado 15 minutos
- **AND** se registra VerificacionEnDosPasosFallida y la Directora recibe un aviso

### Requirement: Segundo factor restablecido
Cuando la Dirección restablece el segundo factor de un usuario, su siguiente inicio de sesión MUST seguir el flujo de configuración del primer ingreso. (HU-74 FA-4)

#### Scenario: FA-4 Pérdida del dispositivo
- **GIVEN** un Administrador financiero cuyo segundo factor restableció la Dirección
- **WHEN** inicia sesión con su contraseña
- **THEN** el sistema le pide vincular de nuevo su aplicación autenticadora antes de continuar
