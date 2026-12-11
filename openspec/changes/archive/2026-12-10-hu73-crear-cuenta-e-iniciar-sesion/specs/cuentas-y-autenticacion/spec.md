## ADDED Requirements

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
