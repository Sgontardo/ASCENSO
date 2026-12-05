# desembolsos Specification

## Purpose
Gestión de pagos y desembolsos de becas del Área 4: registro y modificación con OTP de los datos de pago del becario, programación del calendario de desembolsos, confirmación de pagos, fallos y devoluciones, efecto financiero de suspensiones/reactivaciones/revocaciones, alertas de revisión de suspensión y reporte financiero por programa (RF-19 a RF-23; HU-40 a HU-50). Modelo de dominio en `docs/ddd/area-4/`.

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

### Requirement: Programación del calendario según la modalidad
El sistema MUST permitir al Administrador financiero programar los desembolsos de un becario activo para el periodo, MUST proponer el calendario según la modalidad elegida (Mensual: cuotas iguales, una por mes del periodo; Por semestre: un pago al inicio del periodo; Pago directo a la universidad: un pago a la universidad aliada al inicio del periodo) y MUST registrar cada desembolso en estado Programado con fecha, monto y destinatario. (RF-19, HU-42)

#### Scenario: CA-42.1 Mensual
- **GIVEN** una beca Activa con monto aprobado de 1.200 en un periodo de 4 meses
- **WHEN** el Administrador financiero elige la modalidad Mensual
- **THEN** el sistema propone 4 desembolsos de 300 al Becario

#### Scenario: CA-42.2 Pago directo
- **GIVEN** la modalidad Pago directo a la universidad
- **WHEN** el Administrador financiero programa
- **THEN** el destinatario de cada desembolso es la universidad aliada del Becario

#### Scenario: Por semestre
- **GIVEN** una beca Activa con monto aprobado de 1.200
- **WHEN** el Administrador financiero elige Por semestre
- **THEN** el sistema propone un desembolso de 1.200 al inicio del periodo

#### Scenario: Cuotas que no dividen exacto
- **GIVEN** un monto aprobado de 1.000 en un periodo de 3 meses
- **WHEN** el Administrador financiero elige Mensual
- **THEN** las 3 cuotas suman exactamente 1.000 (la diferencia de redondeo se absorbe en la última)

#### Scenario: Ajuste y confirmación
- **GIVEN** un calendario propuesto
- **WHEN** el Administrador financiero ajusta una fecha y confirma
- **THEN** el sistema registra cada desembolso como Programado y se registra CalendarioDeDesembolsosProgramado

### Requirement: Tope por becario y periodo
El sistema MUST rechazar un calendario cuya suma supere el monto aprobado del periodo, e informar el monto máximo disponible; MUST rechazar fechas fuera del periodo académico y montos menores o iguales a cero. Programar MUST NOT consumir presupuesto nuevo del programa. (RN-18, HU-42 FA-4, FA-5)

#### Scenario: CA-42.3 Tope
- **GIVEN** un monto aprobado de 1.200
- **WHEN** se confirma un calendario que suma 1.300
- **THEN** el sistema lo rechaza e informa el máximo 1.200

#### Scenario: FA-5 Fecha fuera del periodo
- **GIVEN** un desembolso con fecha fuera del periodo académico
- **WHEN** el Administrador financiero confirma
- **THEN** el sistema señala el desembolso y no registra el calendario

#### Scenario: Monto no positivo
- **GIVEN** un desembolso con monto 0
- **WHEN** el Administrador financiero confirma
- **THEN** el sistema lo rechaza

#### Scenario: El programa no consume presupuesto
- **GIVEN** un calendario válido
- **WHEN** se registra
- **THEN** no se publica ningún evento que modifique el presupuesto comprometido del programa

### Requirement: Agregar desembolsos a un calendario existente
Si la beca ya tiene desembolsos en el periodo, el sistema MUST permitir agregar otros mientras la suma de Programados, Detenidos y Pagados no supere el monto aprobado. (HU-42 FA-6)

#### Scenario: CA-42.6 Agregar sin exceder
- **GIVEN** 900 ya programados de un monto aprobado de 1.200
- **WHEN** el Administrador financiero agrega un desembolso de 400
- **THEN** el sistema lo rechaza

#### Scenario: Agregar dentro del tope
- **GIVEN** 900 ya programados de un monto aprobado de 1.200
- **WHEN** el Administrador financiero agrega un desembolso de 300
- **THEN** el desembolso queda Programado en el mismo calendario

### Requirement: Solo becas Activas o Renovadas
El sistema MUST permitir programar desembolsos únicamente para becas Activas o Renovadas y MUST informar el estado cuando la beca esté en otro. (RF-19, HU-42 FA-1)

#### Scenario: CA-42.5 Solo activas
- **GIVEN** una beca Suspendida
- **WHEN** el Administrador financiero intenta programar
- **THEN** el sistema lo rechaza e informa que solo se programan becas Activas o Renovadas

#### Scenario: Bandeja de becas por programar
- **GIVEN** becas Activas, Renovadas y Suspendidas, algunas con calendario en el periodo
- **WHEN** el Administrador financiero abre "Becas por programar"
- **THEN** ve solo las Activas o Renovadas sin calendario, con el becario, el programa, el monto aprobado del periodo y si tienen datos de pago registrados

### Requirement: Compromiso aprobado cuando el programa lo exige
Si el programa exige compromiso firmado, el sistema MUST permitir programar solo cuando está Aprobado e MUST indicar su estado en caso contrario. (RN-17, HU-42 FA-2)

#### Scenario: CA-42.4 Compromiso pendiente
- **GIVEN** una beca de un programa con compromiso en estado En revisión
- **WHEN** el Administrador financiero intenta programar
- **THEN** el sistema lo rechaza e indica el estado del compromiso

### Requirement: Datos de pago del destinatario
Si la modalidad paga al becario y este no tiene datos de pago registrados, el sistema MUST NOT permitir programar con esa modalidad y MUST notificar al Becario que debe registrarlos. (HU-42 FA-3)

#### Scenario: FA-3 Sin datos de pago
- **GIVEN** una modalidad que paga al Becario y un Becario sin datos de pago
- **WHEN** el Administrador financiero intenta programar
- **THEN** el sistema no lo permite
- **AND** el Becario recibe la notificación de que debe registrar sus datos de pago

#### Scenario: Pago directo no exige datos del becario
- **GIVEN** la modalidad Pago directo a la universidad y un Becario sin datos de pago
- **WHEN** el Administrador financiero programa
- **THEN** el calendario se registra

### Requirement: Aviso de pago directo al registrar datos de pago
Cuando todos los desembolsos de la beca van a la universidad aliada, al intentar registrar datos de pago el sistema MUST informar al Becario que no necesita registrar datos propios. (HU-40 FA-4)

#### Scenario: FA-4 Pago directo a la universidad
- **GIVEN** un Becario cuyos desembolsos van todos a la universidad aliada
- **WHEN** intenta registrar datos de pago
- **THEN** el sistema le informa que no necesita registrarlos

### Requirement: Notificación del calendario y bitácora
El sistema MUST notificar al Becario su calendario (fechas, montos y destinatario) solo si quedó guardado, y MUST registrar en la bitácora CalendarioDeDesembolsosProgramado y DesembolsoProgramado con el actor, la beca, la fecha y la hora, junto con el cambio. Una falla al notificar MUST NOT revertirlo. (RN-03, HU-42)

#### Scenario: Notificación al Becario
- **GIVEN** un calendario programado
- **WHEN** queda guardado
- **THEN** el Becario recibe su calendario con las fechas, los montos y el destinatario

#### Scenario: Calendario rechazado no deja rastro
- **GIVEN** un calendario que supera el tope
- **WHEN** el sistema lo rechaza
- **THEN** no hay fila de bitácora ni notificación

### Requirement: Acceso del Administrador financiero
Solo el Administrador financiero, con sesión con verificación en dos pasos, MUST poder programar desembolsos; el servidor MUST verificarlo en cada operación a partir del token y MUST negar el acceso en cualquier otro caso. (RN-12, HU-42)

#### Scenario: Rol o sesión sin permiso
- **GIVEN** un Becario, un Coordinador, o un Administrador financiero sin verificación en dos pasos
- **WHEN** intenta programar un calendario
- **THEN** se le niega el acceso y no se registra nada
