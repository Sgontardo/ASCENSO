# Spec Delta: cuentas-y-autenticacion

## Purpose

Permitir que postulantes y becarios creen su cuenta e inicien sesión de forma segura, y exigir verificación en dos pasos al personal con acceso financiero o de decisión (RF-37 y restricción técnica del cliente; HU-73, HU-74).

## ADDED Requirements

### Requirement: Crear cuenta de postulante
El sistema MUST crear una cuenta de postulante solo con nombre, un correo no registrado, una contraseña de al menos 10 caracteres con letras y números y la aceptación del tratamiento de datos personales; la cuenta MUST quedar pendiente de verificación del correo. (HU-73)

#### Scenario: Cuenta nueva
- **GIVEN** un correo que no está registrado
- **WHEN** el postulante crea su cuenta con una contraseña válida y acepta el tratamiento de datos
- **THEN** la cuenta queda pendiente de verificación con el rol Postulante
- **AND** se envía un enlace de verificación a ese correo

#### Scenario: Contraseña débil
- **GIVEN** un postulante creando su cuenta
- **WHEN** ingresa una contraseña de 8 caracteres
- **THEN** el sistema indica la política de contraseñas y no crea la cuenta

### Requirement: Correo ya registrado
Si el correo ya pertenece a una cuenta, el sistema MUST rechazar la creación sin revelar datos de esa cuenta y MUST ofrecer recuperar la contraseña. (HU-73 FA-1, CA-73.3)

#### Scenario: Correo duplicado
- **GIVEN** un correo ya registrado
- **WHEN** alguien intenta crear otra cuenta con ese correo
- **THEN** el sistema lo rechaza sin mostrar datos de la cuenta existente y ofrece recuperar la contraseña

### Requirement: Verificación del correo
El sistema MUST permitir iniciar sesión solo a cuentas con el correo verificado; el enlace de verificación MUST vencer a las 24 horas y poder reenviarse. (HU-73 pasos 5 y 6, FA-3, CA-73.1, CA-73.2)

#### Scenario: Cuenta sin verificar
- **GIVEN** una cuenta que no verificó su correo
- **WHEN** intenta iniciar sesión
- **THEN** el sistema le pide verificar el correo

#### Scenario: Cuenta verificada
- **GIVEN** un postulante que abrió el enlace de verificación
- **WHEN** inicia sesión con su correo y contraseña
- **THEN** entra a la plataforma y se le lleva a registrar su perfil

#### Scenario: Enlace vencido
- **GIVEN** un enlace de verificación enviado hace 25 horas
- **WHEN** el postulante lo abre
- **THEN** el sistema indica que venció y ofrece reenviarlo

### Requirement: Bloqueo por intentos fallidos
Tras 5 intentos fallidos de inicio de sesión (configurable), la cuenta MUST quedar bloqueada 15 minutos y el titular MUST recibir un aviso en su correo. (HU-73 FA-4, CA-73.4)

#### Scenario: Cinco intentos fallidos
- **GIVEN** una cuenta activa
- **WHEN** se ingresan 5 contraseñas incorrectas seguidas
- **THEN** la cuenta queda bloqueada 15 minutos
- **AND** el titular recibe un aviso

### Requirement: Recuperar la contraseña
El sistema MUST permitir al titular pedir un enlace de recuperación a su correo registrado y definir una contraseña nueva que cumpla la política. (HU-73 FA-5)

#### Scenario: Recuperación
- **GIVEN** un postulante que olvidó su contraseña
- **WHEN** pide recuperarla y define una nueva contraseña válida desde el enlace recibido
- **THEN** puede iniciar sesión con la nueva contraseña
- **AND** la bitácora registra ContrasenaRestablecida

### Requirement: Una sola cuenta para postulante y becario
Cuando un postulante acepta una oferta de beca, el sistema MUST agregar el rol Becario/a a su misma cuenta, sin crear otra. (HU-73 FA-6, CA-73.5)

#### Scenario: Aceptación de una oferta
- **GIVEN** un postulante con cuenta activa
- **WHEN** acepta una oferta de beca
- **THEN** su misma cuenta tiene los roles Postulante y Becario/a

### Requirement: Segundo factor obligatorio para el personal
El sistema MUST exigir, en cada inicio de sesión de un usuario Coordinador, Miembro del comité (interno o externo), Administrador financiero, Dirección o de cualquier tipo interno, un código válido de su aplicación autenticadora después de la contraseña. (RN-12, HU-74, CA-74.2)

#### Scenario: Comité externo
- **GIVEN** un Miembro del comité externo a la Fundación con contraseña correcta
- **WHEN** inicia sesión
- **THEN** el sistema le exige el segundo factor antes de abrir la sesión

#### Scenario: Postulante
- **GIVEN** un Postulante con contraseña correcta
- **WHEN** inicia sesión
- **THEN** el sistema no le pide segundo factor

### Requirement: Sesión sin segundo factor no opera
El sistema MUST negar toda operación de esos roles a una sesión que no completó el segundo factor, también si se llama directamente al servidor. (HU-74 FA-3, CA-74.1, CA-74.4)

#### Scenario: Sin segundo factor en finanzas
- **GIVEN** un Administrador financiero con contraseña correcta que no ingresó el segundo factor
- **WHEN** intenta abrir una pantalla financiera
- **THEN** no accede y se le lleva a la verificación

#### Scenario: Llamada directa al servidor
- **GIVEN** una sesión de Coordinador sin segundo factor
- **WHEN** se llama directamente a la operación de revocar una beca
- **THEN** el servidor la rechaza

### Requirement: Configuración del segundo factor en el primer ingreso
Si un usuario que lo requiere aún no configuró su segundo factor, el sistema MUST mostrarle cómo vincular su aplicación autenticadora y MUST pedirle confirmar un código antes de continuar. (HU-74 FA-1)

#### Scenario: Primer ingreso
- **GIVEN** un Coordinador recién creado sin segundo factor configurado
- **WHEN** inicia sesión con su contraseña
- **THEN** el sistema le muestra el código para vincular su aplicación y le pide confirmar un código
- **AND** al confirmarlo abre la sesión verificada y registra SegundoFactorConfigurado

### Requirement: Bloqueo por códigos inválidos
Tras 5 códigos incorrectos o vencidos (configurable), el sistema MUST bloquear el inicio de sesión 15 minutos, registrar el evento y avisar al usuario. (HU-74 FA-2, CA-74.3)

#### Scenario: Cinco códigos incorrectos
- **GIVEN** una Directora con contraseña correcta
- **WHEN** ingresa 5 códigos incorrectos
- **THEN** el inicio de sesión queda bloqueado 15 minutos
- **AND** se registra VerificacionEnDosPasosFallida y la Directora recibe un aviso
