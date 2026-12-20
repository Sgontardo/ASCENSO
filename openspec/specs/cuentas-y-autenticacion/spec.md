# cuentas-y-autenticacion Specification

## Purpose

Crear cuentas de postulantes, iniciar sesión y exigir la verificación en dos pasos al personal (Área 7, HU-73 y HU-74).

## Requirements

### Requirement: Crear cuenta de postulante
El sistema MUST crear una cuenta de postulante solo con nombre, un correo no registrado, una contraseña de al menos 10 caracteres con letras y números y la aceptación del tratamiento de datos personales. La cuenta MUST quedar pendiente de verificación con el rol Postulante, MUST enviarse un enlace de verificación al correo y MUST registrarse CuentaCreada. (RF-37, HU-73 pasos 1 a 5, FA-2)

#### Scenario: Cuenta nueva
- **GIVEN** un correo que no está registrado
- **WHEN** el postulante crea su cuenta con una contraseña válida y acepta el tratamiento de datos
- **THEN** la cuenta queda pendiente de verificación con el rol Postulante
- **AND** se envía un enlace de verificación a ese correo
- **AND** se registra CuentaCreada

#### Scenario: FA-2 Contraseña débil
- **GIVEN** un postulante creando su cuenta
- **WHEN** ingresa una contraseña de 8 caracteres
- **THEN** el sistema indica la política de contraseñas y no crea la cuenta

#### Scenario: Sin aceptar el tratamiento de datos
- **GIVEN** un postulante creando su cuenta
- **WHEN** envía el formulario sin aceptar el tratamiento de datos personales
- **THEN** el sistema no crea la cuenta

### Requirement: Correo ya registrado
Si el correo ya pertenece a una cuenta, el sistema MUST rechazar la creación sin revelar datos de esa cuenta y MUST ofrecer recuperar la contraseña. (HU-73 FA-1, CA-73.3)

#### Scenario: CA-73.3 Correo duplicado
- **GIVEN** un correo ya registrado
- **WHEN** alguien intenta crear otra cuenta con ese correo
- **THEN** el sistema lo rechaza sin mostrar datos de la cuenta existente
- **AND** ofrece recuperar la contraseña

### Requirement: Verificación del correo
El sistema MUST permitir iniciar sesión solo a cuentas activas con el correo verificado. Al abrir el enlace, la cuenta MUST activarse y MUST registrarse CorreoVerificado. El enlace MUST vencer a las 24 horas y poder reenviarse. (HU-73 pasos 6 y 7, FA-3, CA-73.1, CA-73.2)

#### Scenario: CA-73.1 Cuenta verificada
- **GIVEN** un postulante con cuenta nueva
- **WHEN** abre el enlace de verificación e inicia sesión con su correo y contraseña
- **THEN** entra a la plataforma y se le lleva a registrar su perfil
- **AND** se registra CorreoVerificado

#### Scenario: CA-73.2 Cuenta sin verificar
- **GIVEN** una cuenta que no verificó su correo
- **WHEN** intenta iniciar sesión
- **THEN** el sistema le pide verificar el correo

#### Scenario: FA-3 Enlace vencido
- **GIVEN** un enlace de verificación enviado hace 25 horas
- **WHEN** el postulante lo abre
- **THEN** el sistema indica que venció y ofrece reenviarlo

### Requirement: Bloqueo por intentos fallidos
Tras 5 intentos fallidos de inicio de sesión (configurable), la cuenta MUST quedar bloqueada 15 minutos, el titular MUST recibir un aviso en su correo y MUST registrarse CuentaBloqueada. (HU-73 FA-4, CA-73.4)

#### Scenario: CA-73.4 Cinco intentos fallidos
- **GIVEN** una cuenta activa
- **WHEN** se ingresan 5 contraseñas incorrectas seguidas
- **THEN** la cuenta queda bloqueada 15 minutos
- **AND** el titular recibe un aviso
- **AND** se registra CuentaBloqueada

#### Scenario: Fin del bloqueo
- **GIVEN** una cuenta bloqueada hace 16 minutos
- **WHEN** el titular inicia sesión con la contraseña correcta
- **THEN** entra a la plataforma

### Requirement: Recuperar la contraseña
El sistema MUST permitir al titular pedir un enlace de recuperación a su correo registrado y definir una contraseña nueva que cumpla la política; MUST registrarse ContrasenaRestablecida. (HU-73 FA-5)

#### Scenario: FA-5 Recuperación
- **GIVEN** un postulante que olvidó su contraseña
- **WHEN** pide recuperarla y define una nueva contraseña válida desde el enlace recibido
- **THEN** puede iniciar sesión con la nueva contraseña
- **AND** se registra ContrasenaRestablecida

### Requirement: Una sola cuenta para postulante y becario
Cuando un postulante acepta una oferta de beca, el sistema MUST agregar el rol Becario/a a su misma cuenta, sin crear otra. (HU-73 FA-6, CA-73.5)

#### Scenario: CA-73.5 Aceptación de una oferta
- **GIVEN** un postulante con cuenta activa
- **WHEN** acepta una oferta de beca
- **THEN** su misma cuenta tiene los roles Postulante y Becario/a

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

### Requirement: Propagación del atributo identificacion a Keycloak
Al recibir `PerfilDePostulanteRegistrado` o `PerfilDePostulanteActualizado` (en sobre común `tipo`/`contenido` o sobre legado `nombre`/`datos`) con `cuentaId` e `identificacion` válidos, `Ascenso.Administracion` MUST establecer el atributo `identificacion` en la cuenta de Keycloak de forma idempotente preservando `becarioId` y demás atributos, y MUST NOT registrar `identificacion` en eventos ni bitácora. (HU-73, HU-40, RD-25)

#### Scenario: Evento en sobre común propaga identificacion
- **GIVEN** una cuenta en Keycloak con el atributo `becarioId`
- **WHEN** llega `PerfilDePostulanteActualizado` con `cuentaId` e `identificacion: "V-12345678"`
- **THEN** Keycloak guarda `identificacion = "V-12345678"` preservando `becarioId`
- **AND** el reenvío con el mismo `eventoId` es idempotente y no vuelve a escribir

#### Scenario: Evento en sobre legado de Postulaciones con PascalCase
- **GIVEN** un evento `PerfilDePostulanteRegistrado` recibido con `nombre` y `datos` en PascalCase (`CuentaId`, `Identificacion`)
- **WHEN** `EventosInternosController` lo recibe y se procesa la bandeja
- **THEN** se propaga `identificacion` a Keycloak sin error

#### Scenario: Evento sin identificacion no bloquea la bandeja
- **GIVEN** un evento histórico de perfil sin el campo `identificacion`
- **WHEN** se procesa en la bandeja de `Administracion`
- **THEN** finaliza sin error y no invoca a Keycloak

#### Scenario: Falla de Keycloak reintenta sin descartar
- **GIVEN** Keycloak devuelve error de integración al establecer el atributo
- **WHEN** se procesa el evento de perfil
- **THEN** el manejador devuelve fallo de integración para que la bandeja reintente
