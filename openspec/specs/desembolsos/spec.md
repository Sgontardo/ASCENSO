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

### Requirement: Registro de un desembolso fallido
El sistema MUST permitir marcar Fallido un desembolso Programado cuya transferencia no llegó a salir, con motivo y fecha, sin modificar el desembolsado ni el comprometido, y MUST notificar al Becario. (RF-20, HU-44 FA-1)

#### Scenario: CA-44.2 Falla
- **GIVEN** un desembolso Programado de 300
- **WHEN** el Administrador financiero registra una falla con su motivo
- **THEN** el desembolso queda Fallido y el desembolsado no cambia
- **AND** se registra DesembolsoFallido y el Becario es notificado

#### Scenario: Falla de un desembolso que no está Programado
- **GIVEN** un desembolso Pagado
- **WHEN** el Administrador financiero intenta registrar una falla
- **THEN** el sistema lo rechaza

### Requirement: Registro de un desembolso devuelto
El sistema MUST permitir marcar Devuelto un desembolso Pagado, con fecha, monto devuelto (no mayor al pagado), motivo y referencia bancaria; MUST publicar DesembolsoDevuelto para que el programa traslade el monto de desembolsado a comprometido, y MUST notificar al Becario el motivo y pedirle verificar sus datos de pago. (RF-20, HU-44)

#### Scenario: CA-44.1 Devolución
- **GIVEN** un desembolso Pagado de 300
- **WHEN** el Administrador financiero registra su devolución
- **THEN** queda Devuelto
- **AND** se publica DesembolsoDevuelto para que el desembolsado baje 300 y el comprometido suba 300
- **AND** el Becario recibe el aviso con el motivo y la acción de verificar sus datos de pago

#### Scenario: FA-2 Devolución sin motivo
- **GIVEN** una devolución sin motivo
- **WHEN** el Administrador financiero confirma
- **THEN** el sistema exige el motivo y no registra nada

#### Scenario: Monto devuelto mayor al pagado
- **GIVEN** un desembolso Pagado de 300
- **WHEN** el Administrador financiero registra una devolución de 350
- **THEN** el sistema la rechaza

### Requirement: Reprogramación de un desembolso fallido o devuelto
El sistema MUST resolver cada desembolso Fallido o Devuelto con un desembolso nuevo Programado que lo referencia, validando el tope del periodo, y el original MUST conservarse como registro histórico. (RD-14, INV-CAL-08)

#### Scenario: CA-44.3 Reprogramación
- **GIVEN** un desembolso Devuelto de 300 con la beca Activa
- **WHEN** el Administrador financiero lo reprograma para el 2026-12-15
- **THEN** existe un desembolso Programado de 300 que referencia al original, y el original sigue Devuelto
- **AND** se registra DesembolsoReprogramado

#### Scenario: Reprogramación que supera el tope
- **GIVEN** un periodo cuyo tope ya está cubierto por otros desembolsos
- **WHEN** el Administrador financiero reprograma un Devuelto
- **THEN** el sistema rechaza la reprogramación e informa el máximo disponible

### Requirement: Sin volver atrás
Un desembolso Fallido o Devuelto MUST NOT volver a Programado ni pasar a Pagado. (RD-14)

#### Scenario: CA-44.4 Sin volver atrás
- **GIVEN** un desembolso Fallido
- **WHEN** se intenta cambiarlo a Programado o a Pagado
- **THEN** el sistema lo rechaza

### Requirement: Reprogramación según el estado de la beca
Al reprogramar, el desembolso nuevo MUST quedar Programado si la beca está Activa o Renovada y Detenido si está Suspendida; si la beca está Revocada o Concluida, el sistema MUST NOT reprogramar, MUST cancelar el pendiente y MUST publicar DesembolsoCancelado para que el programa libere el monto. (HU-44 FA-3, FA-4)

#### Scenario: FA-3 Beca suspendida
- **GIVEN** un desembolso Devuelto de una beca Suspendida
- **WHEN** el Administrador financiero lo reprograma
- **THEN** el desembolso nuevo queda Detenido y se programará si la beca se reactiva

#### Scenario: CA-44.5 Beca revocada
- **GIVEN** un desembolso Devuelto de una beca Revocada
- **WHEN** se resuelve
- **THEN** se cancela y se publica DesembolsoCancelado para que el monto vuelva al disponible del programa

### Requirement: Desembolsos por resolver
El sistema MUST mostrar en la bandeja "Desembolsos por resolver" los Fallidos y Devueltos sin reprogramación ni cancelación, y MUST NOT contarlos como pagados en ningún reporte. (HU-44 FA-5)

#### Scenario: CA-44.6 No cuenta como pagado
- **GIVEN** un desembolso Fallido sin resolver
- **WHEN** se consulta el reporte financiero
- **THEN** no suma en desembolsado

#### Scenario: Bandeja
- **GIVEN** un Fallido y un Devuelto sin resolver y un Devuelto ya reprogramado
- **WHEN** el Administrador financiero abre "Desembolsos por resolver"
- **THEN** ve solo los dos sin resolver

### Requirement: Bitácora y acceso
Cada falla, devolución, reprogramación y cancelación MUST quedar en la bitácora con el actor, el desembolso, la fecha y la hora, junto con el cambio; y solo el Administrador financiero con verificación en dos pasos MUST poder registrarlas. (RN-03, RN-12)

#### Scenario: Registro en bitácora
- **GIVEN** una devolución registrada
- **WHEN** se guarda
- **THEN** la bitácora contiene DesembolsoDevuelto con el actor, el desembolso, el monto, la fecha y la hora

#### Scenario: Rol o sesión sin permiso
- **GIVEN** un Coordinador o un Administrador financiero sin verificación en dos pasos
- **WHEN** intenta registrar una falla
- **THEN** se le niega el acceso y el desembolso no cambia

### Requirement: Detención de los desembolsos de una beca suspendida
Cuando una beca se suspende, el sistema MUST cambiar a Detenido todos sus desembolsos Programados, MUST dejar sin cambios los Pagados y MUST NOT liberar el presupuesto comprometido. (RF-21, HU-45, INV-CAL-10)

#### Scenario: CA-45.1 Detener los desembolsos (lado financiero)
- **GIVEN** una beca Activa con 2 desembolsos Programados
- **WHEN** el sistema recibe BecaSuspendida de esa beca
- **THEN** ambos desembolsos quedan Detenidos
- **AND** se registra DesembolsoDetenido por cada uno

#### Scenario: CA-45.2 Presupuesto intacto
- **GIVEN** una beca con 600 en desembolsos Programados
- **WHEN** se detienen
- **THEN** no se publica ningún evento que modifique el presupuesto comprometido del programa

#### Scenario: Los Pagados no cambian
- **GIVEN** una beca con un desembolso Pagado y uno Programado
- **WHEN** el sistema recibe BecaSuspendida
- **THEN** el Pagado permanece Pagado y el Programado queda Detenido

#### Scenario: Beca sin calendario
- **GIVEN** una beca sin desembolsos programados
- **WHEN** el sistema recibe BecaSuspendida
- **THEN** no hay desembolsos que detener y el estado de la beca se actualiza en el servicio

### Requirement: Consumo idempotente de BecaSuspendida
El sistema MUST procesar BecaSuspendida una sola vez por evento, MUST ignorar un evento con una versión de estado anterior a la ya registrada y MUST dejar el mismo resultado si el evento se entrega varias veces. (RNF de consistencia, HU-45 FA-3)

#### Scenario: Evento duplicado
- **GIVEN** un BecaSuspendida ya procesado
- **WHEN** llega de nuevo
- **THEN** el estado de los desembolsos queda igual y no se registran nuevos DesembolsoDetenido

#### Scenario: Evento fuera de orden
- **GIVEN** una beca cuya réplica ya refleja una reactivación posterior
- **WHEN** llega un BecaSuspendida con una versión de estado anterior
- **THEN** el sistema lo ignora

### Requirement: Información de la suspensión para el Becario
El sistema MUST conservar el motivo, lo que el becario debe resolver y la fecha de revisión de la suspensión recibidos en el evento, para mostrarlos con los desembolsos Detenidos. (RF-21, HU-49 FA-3)

#### Scenario: Datos de la suspensión
- **GIVEN** un BecaSuspendida con motivo, acción esperada y fecha de revisión 2027-01-15
- **WHEN** el sistema lo procesa
- **THEN** la información queda disponible para consultar los desembolsos Detenidos de la beca

### Requirement: Notificación a finanzas y bitácora de la detención
El sistema MUST registrar en la bitácora DesembolsoDetenido por cada desembolso, con la beca, la fecha y la hora, junto con el cambio, y MUST notificar al Administrador financiero los desembolsos detenidos solo si el cambio quedó guardado. (RN-03, HU-45)

#### Scenario: Notificación a finanzas
- **GIVEN** una beca con 2 desembolsos Programados que se detienen
- **WHEN** los cambios quedan guardados
- **THEN** el Administrador financiero recibe la lista de los 2 desembolsos detenidos

#### Scenario: Falla al registrar en la bitácora
- **GIVEN** una beca con desembolsos Programados
- **WHEN** el registro en la bitácora no puede guardarse
- **THEN** los desembolsos no cambian y el evento se reintenta

### Requirement: Orden causal de las transiciones financieras
Desembolsos MUST aplicar los efectos de cada transición financiera en el orden de la beca, conservando de forma duradera las entregas que todavía esperan un predecesor. Los efectos, la versión de la réplica y el registro de procesamiento MUST confirmarse en la misma transacción.

#### Scenario: Suspensión recibida antes de su predecesor
- **GIVEN** una réplica con cursor financiero v1
- **WHEN** llega BecaSuspendida v3 con predecesor v2 y el servicio se reinicia
- **THEN** el pendiente sobrevive al reinicio y la activación v2 permite aplicar v3 una sola vez

#### Scenario: Reactivación entregada antes de la suspensión (integración futura de HU-47)
- **GIVEN** una beca Activa con pagos Programados y una suspensión seguida de una reactivación
- **WHEN** Desembolsos recibe primero la reactivación
- **THEN** la conserva pendiente hasta aplicar la suspensión
- **AND** al aplicar la reactivación solo reanuda los pagos del periodo vigente y cancela los de periodos cerrados conforme a HU-47

#### Scenario: Pago posterior a la suspensión
- **GIVEN** un pago confirmado después del instante de la suspensión
- **WHEN** Desembolsos aplica BecaSuspendida
- **THEN** registra el caso mediante el conciliador de HU-43 y conserva el estado Pagado

### Requirement: Avisos de suspensión por destinatario
Comunicaciones MUST publicar un aviso al becario por suspensión con motivo, acción esperada y fecha de revisión o indicación de revisión indefinida. Cada cuenta activa de Finanzas MUST recibir la lista completa de las nuevas detenciones de la operación cuando exista al menos una.

#### Scenario: Cero detenciones
- **WHEN** se suspende una beca sin desembolsos Programados
- **THEN** se genera un aviso al becario y cero avisos financieros

#### Scenario: Dos sobres del mismo hecho
- **WHEN** se reentrega un sobre o se reciben dos sobres con el mismo suspensionId y tipo de aviso
- **THEN** cada cuenta destinataria recibe una sola notificación de ese tipo

### Requirement: Alerta de la fecha de revisión de una suspensión
El sistema MUST notificar al Coordinador responsable cada suspensión Vigente cuya fecha de revisión llegó, con un enlace directo a la beca, generando una alerta en su panel y enviándole un correo con el becario, el programa, el motivo y los días suspendida; y MUST repetir el aviso mientras la suspensión siga Vigente y vencida. MUST NOT alertar suspensiones indefinidas ni resueltas. (RF-21, RN-19, HU-46)

#### Scenario: CA-46.1 Aviso el día exacto
- **GIVEN** una suspensión Vigente con fecha de revisión 2027-01-15
- **WHEN** corre el proceso el 2027-01-15
- **THEN** el Coordinador responsable recibe la alerta con enlace a la beca
- **AND** se registra RevisionDeSuspensionVencida

#### Scenario: Contenido del aviso
- **GIVEN** una suspensión vencida de un becario de un programa, con un motivo y 20 días de suspendida
- **WHEN** el sistema genera el aviso
- **THEN** la alerta y el correo contienen el becario, el programa, el motivo, "20 días suspendida" y el enlace a la beca

#### Scenario: Aún no vence
- **GIVEN** una suspensión Vigente con fecha de revisión 2027-01-15
- **WHEN** corre el proceso el 2027-01-14
- **THEN** no se genera ninguna alerta

#### Scenario: Proceso que no corrió el día de la revisión
- **GIVEN** una suspensión con fecha de revisión 2027-01-15 y un proceso que estuvo detenido hasta el 2027-01-18
- **WHEN** corre el proceso el 2027-01-18
- **THEN** el Coordinador recibe el primer aviso ese día

### Requirement: Suspensiones indefinidas o resueltas no se alertan
El sistema MUST NOT generar esta alerta para una suspensión marcada indefinida ni para una ya resuelta porque la beca fue reactivada o revocada. (HU-46 FA-1, FA-2)

#### Scenario: CA-46.2 Indefinida
- **GIVEN** una suspensión indefinida
- **WHEN** corre el proceso, en cualquier fecha
- **THEN** nunca se genera esta alerta

#### Scenario: CA-46.3 Resuelta por reactivación
- **GIVEN** una beca reactivada antes de su fecha de revisión
- **WHEN** corre el proceso en esa fecha
- **THEN** no se alerta

#### Scenario: Resuelta por revocación
- **GIVEN** una beca revocada mientras estaba suspendida con la revisión vencida
- **WHEN** corre el proceso
- **THEN** no se alerta y se detienen los avisos pendientes de esa beca

### Requirement: Repetición del aviso y escalamiento a la Dirección
Mientras la suspensión siga Vigente y vencida, el sistema MUST repetir el aviso al Coordinador cada 7 días (configurable) y, a partir del tercer aviso, MUST informar también a la Dirección. MUST NOT enviar más de un aviso por suspensión en el mismo día ni antes de cumplirse el intervalo. (HU-46 FA-3)

#### Scenario: CA-46.4 Repetición y escalamiento
- **GIVEN** una revisión vencida sin decisión durante 14 días
- **WHEN** el proceso corre el día de la revisión, 7 días después y 14 días después
- **THEN** el Coordinador recibió 3 avisos
- **AND** la Dirección fue informada con el tercero

#### Scenario: Sin aviso antes del intervalo
- **GIVEN** una suspensión que ya recibió su primer aviso
- **WHEN** el proceso corre los 6 días siguientes
- **THEN** no se genera un nuevo aviso

#### Scenario: Una sola alerta por día
- **GIVEN** una suspensión que ya recibió su aviso de hoy
- **WHEN** el proceso corre de nuevo el mismo día
- **THEN** no se genera un aviso duplicado

#### Scenario: Intervalo configurable
- **GIVEN** un intervalo de repetición configurado en 3 días
- **WHEN** el proceso corre a los 3 días del primer aviso
- **THEN** se genera el segundo aviso

### Requirement: Suspensión por pausa solicitada
Si la suspensión es de tipo pausa solicitada, la fecha de revisión MUST ser el fin de la pausa y el aviso MUST pedir al Coordinador verificar el estatus académico del becario para reactivar la beca. (HU-46 FA-5)

#### Scenario: FA-5 Fin de la pausa
- **GIVEN** una suspensión de tipo pausa solicitada que termina el 2027-06-30
- **WHEN** corre el proceso el 2027-06-30
- **THEN** el aviso indica que debe verificar el estatus académico del Becario para reactivar la beca

### Requirement: Posponer la fecha de revisión
Cuando Seguimiento informa que el Coordinador fijó una nueva fecha de revisión, el sistema MUST actualizar la fecha de la suspensión, MUST reiniciar la cuenta de avisos y MUST NOT avisar hasta la nueva fecha; la beca MUST seguir Suspendida. (HU-46 FA-4)

#### Scenario: FA-4 Posponer la revisión
- **GIVEN** una suspensión con la revisión vencida y un aviso ya enviado
- **WHEN** el sistema recibe FechaDeRevisionModificada con una fecha futura
- **THEN** no se generan avisos hasta esa fecha y la beca sigue Suspendida

#### Scenario: Nueva fecha para una suspensión indefinida
- **GIVEN** una suspensión indefinida
- **WHEN** el sistema recibe FechaDeRevisionModificada con una fecha
- **THEN** la suspensión pasa a alertarse desde esa fecha

#### Scenario: Posponer una suspensión ya resuelta
- **GIVEN** una suspensión resuelta
- **WHEN** el sistema recibe FechaDeRevisionModificada de esa suspensión
- **THEN** lo ignora y la suspensión sigue resuelta

### Requirement: El aviso no cambia el estado de la beca
El sistema MUST NOT cambiar el estado de la beca ni el de sus desembolsos al generar o repetir un aviso; la beca MUST seguir Suspendida hasta que el Coordinador decida. (HU-46, CA-46.5)

#### Scenario: CA-46.5 Sin cambio de estado
- **GIVEN** una revisión vencida sin decisión
- **WHEN** el proceso genera uno o más avisos
- **THEN** la beca sigue Suspendida y sus desembolsos siguen Detenidos

### Requirement: Seguimiento de las suspensiones desde los eventos de la beca
El sistema MUST registrar cada suspensión al recibir BecaSuspendida y MUST resolverla al recibir BecaReactivada o BecaRevocada; MUST procesar cada evento una sola vez por manejador y MUST ignorar un evento con una versión de estado anterior a la ya registrada. MUST avisar solo cuando la beca figure Suspendida en el servicio. (RNF de consistencia)

#### Scenario: Registro de la suspensión
- **GIVEN** un evento BecaSuspendida con fecha de revisión 2027-01-15
- **WHEN** el sistema lo procesa
- **THEN** queda registrada una suspensión Vigente con esa fecha de revisión

#### Scenario: Evento duplicado
- **GIVEN** un BecaSuspendida ya procesado
- **WHEN** llega de nuevo
- **THEN** no se crea una segunda suspensión

#### Scenario: Eventos fuera de orden
- **GIVEN** que BecaReactivada llega antes que el BecaSuspendida anterior
- **WHEN** corre el proceso
- **THEN** no se genera ninguna alerta, porque la beca no figura Suspendida en el servicio

### Requirement: Fallas del proceso diario
El proceso MUST procesar cada suspensión de forma independiente: la falla de una (por ejemplo, no poder obtener el Coordinador responsable) MUST NOT detener las demás ni contar un aviso que no se envió, y MUST reintentarse en la siguiente corrida. (RNF de procesamiento en segundo plano)

#### Scenario: Una suspensión falla y las demás se procesan
- **GIVEN** tres suspensiones vencidas, una cuyo Coordinador responsable no puede obtenerse
- **WHEN** corre el proceso
- **THEN** se generan los avisos de las otras dos
- **AND** la tercera no cuenta aviso y se reintenta en la siguiente corrida

### Requirement: Panel de alertas del Coordinador
El sistema MUST mostrar al Coordinador, en su panel, las alertas de revisión de suspensión de los programas a su cargo cuya suspensión siga Vigente; MUST NOT mostrar alertas de otros programas y MUST exigir sesión con verificación en dos pasos. (HU-46 paso 2, RN-12)

#### Scenario: Ver mis alertas
- **GIVEN** un Coordinador con dos programas a su cargo y alertas en tres programas
- **WHEN** abre su panel
- **THEN** ve solo las alertas vigentes de sus dos programas

#### Scenario: Alerta de una suspensión resuelta
- **GIVEN** una alerta cuya beca fue reactivada
- **WHEN** el Coordinador abre su panel
- **THEN** la alerta ya no aparece

#### Scenario: Sin permiso
- **GIVEN** un Becario, o un Coordinador sin verificación en dos pasos
- **WHEN** consulta las alertas
- **THEN** se le niega el acceso

### Requirement: Bitácora y notificación del aviso
Cada aviso MUST quedar en la bitácora con RevisionDeSuspensionVencida, la beca, la suspensión, el número de aviso, la fecha y la hora, con el sistema como actor, y MUST guardarse junto con la cuenta del aviso: si no puede registrarse, el aviso MUST NOT contarse. La notificación MUST enviarse solo si el aviso quedó guardado, y una falla al enviarla MUST NOT revertirlo. (RN-03, HU-46 Bitácora)

#### Scenario: Registro del aviso
- **GIVEN** un aviso generado
- **WHEN** queda guardado
- **THEN** la bitácora contiene RevisionDeSuspensionVencida con la beca, la suspensión, el número de aviso, la fecha y la hora

#### Scenario: Falla al registrar en la bitácora
- **GIVEN** un aviso por generar
- **WHEN** el registro en la bitácora no puede guardarse
- **THEN** el aviso no se cuenta y se reintenta en la siguiente corrida

#### Scenario: Falla de la notificación
- **GIVEN** un aviso guardado
- **WHEN** el envío del correo falla
- **THEN** el aviso se conserva y el correo se reintenta

### Requirement: Avisos para la suspensión vigente
El proceso diario y el panel MUST limitar los avisos a la suspensión cuyo identificador coincide con la suspensión vigente de la réplica financiera.

#### Scenario: Una suspensión anterior llega después de una segunda suspensión
- **GIVEN** una beca reactivada y suspendida de nuevo con otro suspensionId
- **WHEN** llega un evento tardío de la primera suspensión y se ejecuta el proceso diario
- **THEN** la primera suspensión no genera avisos ni aparece en el panel

### Requirement: Reanudación de los desembolsos de una beca reactivada
Cuando una beca se reactiva, el sistema MUST devolver a Programado los desembolsos Detenidos del periodo vigente, MUST cancelar los Detenidos de periodos ya cerrados y MUST dejar sin cambios los Pagados. (RF-21, HU-47, INV-CAL-11)

#### Scenario: CA-47.1 Reanudación
- **GIVEN** una beca Suspendida con 2 desembolsos Detenidos del periodo vigente
- **WHEN** el sistema recibe BecaReactivada
- **THEN** los 2 desembolsos quedan Programados
- **AND** se registra DesembolsoReanudado por cada uno

#### Scenario: CA-47.4 Periodo cerrado
- **GIVEN** un desembolso Detenido de 300 de un periodo ya terminado
- **WHEN** el sistema recibe BecaReactivada
- **THEN** ese desembolso queda Cancelado
- **AND** se publica DesembolsoCancelado para que el disponible del programa suba 300

#### Scenario: FA-3 Fecha vencida
- **GIVEN** un desembolso Detenido cuya fecha ya pasó
- **WHEN** el sistema recibe BecaReactivada
- **THEN** queda Programado con la fecha de hoy para que el Administrador financiero la ajuste

#### Scenario: Los Pagados no cambian
- **GIVEN** una beca con un Pagado, un Detenido del periodo vigente y un Detenido de un periodo cerrado
- **WHEN** el sistema recibe BecaReactivada
- **THEN** el Pagado permanece, el primer Detenido queda Programado y el segundo Cancelado

### Requirement: Consumo idempotente de BecaReactivada
El sistema MUST procesar BecaReactivada una sola vez por evento, MUST ignorar un evento con una versión de estado anterior a la ya registrada y MUST actualizar la información de la beca para que ya no figure como suspendida. (RNF de consistencia)

#### Scenario: Evento duplicado
- **GIVEN** un BecaReactivada ya procesado
- **WHEN** llega de nuevo
- **THEN** los desembolsos quedan igual y no se registran nuevos DesembolsoReanudado

#### Scenario: Evento fuera de orden
- **GIVEN** una beca cuya réplica ya refleja una revocación posterior
- **WHEN** llega un BecaReactivada con una versión de estado anterior
- **THEN** el sistema lo ignora

#### Scenario: Estado de la beca actualizado
- **GIVEN** una beca Suspendida con motivo y fecha de revisión en el servicio
- **WHEN** se procesa BecaReactivada
- **THEN** la beca figura Activa y la información de la suspensión deja de mostrarse

### Requirement: Notificación a finanzas y bitácora de la reanudación
El sistema MUST registrar en la bitácora DesembolsoReanudado y DesembolsoCancelado con la beca, la fecha y la hora, junto con el cambio, y MUST notificar al Administrador financiero los desembolsos reanudados solo si el cambio quedó guardado. (RN-03, HU-47)

#### Scenario: Notificación a finanzas
- **GIVEN** una beca con 2 desembolsos reanudados
- **WHEN** los cambios quedan guardados
- **THEN** el Administrador financiero recibe la lista de los 2 desembolsos reanudados

#### Scenario: Falla al registrar en la bitácora
- **GIVEN** una beca con desembolsos Detenidos
- **WHEN** el registro en la bitácora no puede guardarse
- **THEN** los desembolsos no cambian y el evento se reintenta

### Requirement: Periodo de reactivación verificable
Desembolsos MUST usar el periodo identificado en BecaReactivada y MUST esperar la aplicación causal de la suspensión conforme a HU-45.

#### Scenario: Evento de reactivación sin periodo válido
- **GIVEN** una beca suspendida con pagos Detenidos y una réplica con un periodo anterior
- **WHEN** llega BecaReactivada sin un periodo válido
- **THEN** el evento queda pendiente de corrección y los pagos permanecen Detenidos

#### Scenario: Reactivación antes de la suspensión
- **GIVEN** una réplica sin el predecesor financiero de la reactivación
- **WHEN** llega BecaReactivada
- **THEN** el emisor conserva el mensaje para reintentar sin adelantar la réplica ni cerrar revisiones
- **AND** tras la suspensión el reintento aplica el cambio una sola vez aunque se haya pospuesto la revisión

### Requirement: Reactivación autorizada y matrícula acreditada
Gestión MUST exigir Coordinador con segundo factor, alcance de programa, ausencia de conflicto, justificación y matrícula vigente verificada para reactivar una beca suspendida.

#### Scenario: CA-47.2 Evidencia de matrícula
- **GIVEN** una beca suspendida y una decisión autorizada
- **WHEN** el proveedor certifica la inscripción o la referencia coincide con la certificación de la beca y periodo vigentes
- **THEN** la beca queda Activa, la suspensión queda resuelta y se publica BecaReactivada por outbox

#### Scenario: CA-47.3 Estado final
- **GIVEN** una beca Revocada o Concluida
- **WHEN** se solicita reactivarla
- **THEN** se rechaza la transición sin emitir BecaReactivada

### Requirement: Liberación parcial por periodo cerrado
Programas MUST liberar una sola vez el importe pendiente cancelado del periodo indicado y conservar el cupo y los pagos realizados.

#### Scenario: Cancelación repetida o posterior al cierre
- **GIVEN** una reserva ya cerrada o una cancelación ya aplicada
- **WHEN** llega DesembolsoCancelado por PeriodoCerrado para el mismo desembolso
- **THEN** el disponible permanece sin cambios

### Requirement: Cancelación de los desembolsos de una beca revocada o concluida
Cuando una beca se revoca o concluye, el sistema MUST cambiar a Cancelado todos sus desembolsos Programados y Detenidos, MUST conservar los Pagados como desembolsados y MUST publicar DesembolsoCancelado por cada desembolso cancelado para trazabilidad y avisos. Programas MUST liberar el saldo pendiente por el evento de fin de beca. (RF-22, HU-48, HU-58, INV-CAL-12)

#### Scenario: CA-48.1 Revocación (lado financiero)
- **GIVEN** una beca Activa con 1.200 aprobados, 600 pagados y 2 desembolsos Programados de 300
- **WHEN** el sistema recibe BecaRevocada
- **THEN** los 2 desembolsos quedan Cancelados
- **AND** se publica DesembolsoCancelado por cada uno y Programas reduce el comprometido en 600 una sola vez al aplicar BecaRevocada
- **AND** los 600 pagados siguen como desembolsados

#### Scenario: Desembolsos Detenidos
- **GIVEN** una beca Suspendida con un desembolso Detenido
- **WHEN** el sistema recibe BecaRevocada
- **THEN** el desembolso Detenido queda Cancelado

#### Scenario: CA-48.7 Beca Otorgada
- **GIVEN** una beca Otorgada sin desembolsos
- **WHEN** el sistema recibe BecaRevocada
- **THEN** no hay desembolsos que cancelar y el estado de la beca se actualiza en el servicio

#### Scenario: Beca concluida
- **GIVEN** una beca con un Pagado y un Programado del periodo que terminó
- **WHEN** el sistema recibe BecaConcluida
- **THEN** el Programado queda Cancelado y el Pagado se conserva

#### Scenario: Fallidos y Devueltos sin resolver
- **GIVEN** una beca con un desembolso Devuelto sin resolver
- **WHEN** el sistema recibe BecaRevocada
- **THEN** el Devuelto se cancela y se publica DesembolsoCancelado

### Requirement: Detección de pagos posteriores al cambio de estado
Si, al procesar un cambio de estado de la beca (suspensión, revocación o conclusión), el sistema encuentra desembolsos confirmados como Pagados después del instante de ese cambio, MUST registrar PagoPosteriorAlCambioDeEstado por cada uno y MUST alertar al Administrador financiero para su conciliación, sin revertir los pagos. (RD-13, HU-48 FA-4)

#### Scenario: Pago confirmado después de la revocación
- **GIVEN** una beca revocada en el instante T y un desembolso confirmado Pagado en T + 2 segundos
- **WHEN** el sistema procesa BecaRevocada
- **THEN** registra PagoPosteriorAlCambioDeEstado y alerta al Administrador financiero
- **AND** el desembolso permanece Pagado

#### Scenario: Pago confirmado antes de la revocación
- **GIVEN** una beca revocada en el instante T y un desembolso confirmado Pagado en T − 2 segundos
- **WHEN** el sistema procesa BecaRevocada
- **THEN** no hay alerta de conciliación y el desembolso permanece Pagado

### Requirement: Consumo idempotente de BecaRevocada y BecaConcluida
El sistema MUST procesar cada evento una sola vez, MUST ignorar un evento con una versión de estado anterior a la ya registrada y MUST tratar Revocada y Concluida como estados finales en el servicio. (RNF de consistencia, RN-19)

#### Scenario: Evento duplicado
- **GIVEN** un BecaRevocada ya procesado
- **WHEN** llega de nuevo
- **THEN** no se publican nuevos DesembolsoCancelado ni cambia nada

#### Scenario: Estado final
- **GIVEN** una beca Revocada en el servicio
- **WHEN** llega un evento de reactivación o renovación de esa beca
- **THEN** el sistema lo ignora y la beca permanece Revocada

### Requirement: Notificación a finanzas y bitácora de la cancelación
El sistema MUST registrar en la bitácora DesembolsoCancelado con la beca, la causa, la fecha y la hora, junto con el cambio, y MUST notificar al Administrador financiero los desembolsos cancelados solo si el cambio quedó guardado. (RN-03, HU-48)

#### Scenario: Notificación a finanzas
- **GIVEN** una beca con 2 desembolsos cancelados
- **WHEN** los cambios quedan guardados
- **THEN** el Administrador financiero recibe la lista de los 2 desembolsos cancelados

#### Scenario: Falla al registrar en la bitácora
- **GIVEN** una beca con desembolsos Programados
- **WHEN** el registro en la bitácora no puede guardarse
- **THEN** los desembolsos no cambian y el evento se reintenta

### Requirement: Liberación de la reserva por fin de beca
Programas MUST cerrar el saldo pendiente al aplicar BecaRevocada o BecaConcluida y MUST preservar los pagos. DesembolsoCancelado por revocación o conclusión no genera otra liberación. Ante una cancelación parcial por PeriodoCerrado, el total liberado MUST ser el mismo en cualquier orden de entrega con el evento terminal.

#### Scenario: Entrega invertida entre liberación parcial y cierre
- **GIVEN** una reserva con 600 de saldo pendiente, de los cuales 200 corresponden a una cancelación por PeriodoCerrado
- **WHEN** Programas procesa la cancelación y una revocación en cualquiera de los dos órdenes, con entregas duplicadas
- **THEN** libera 600 en total, conserva los importes desembolsados y libera el cupo una sola vez

### Requirement: Consulta del calendario y estado de los desembolsos
El sistema MUST mostrar al Becario, por periodo, cada desembolso de su beca con fecha, monto, destinatario y estado, el total pagado frente al monto aprobado y el pendiente; si el desembolso está Pagado, MUST mostrar la fecha de pago y la referencia. (RF-19, RF-20, HU-49)

#### Scenario: CA-49.1 Calendario
- **GIVEN** una beca con monto aprobado de 1.200, un desembolso Pagado de 300 y tres Programados de 300
- **WHEN** el Becario consulta
- **THEN** ve pagado 300, pendiente 900 y los cuatro desembolsos con su estado

#### Scenario: Desembolso Pagado
- **GIVEN** un desembolso Pagado con fecha de pago y referencia
- **WHEN** el Becario consulta
- **THEN** ve la fecha de pago y la referencia de ese desembolso

#### Scenario: Destinatario
- **GIVEN** desembolsos al Becario y desembolsos a la universidad aliada
- **WHEN** el Becario consulta
- **THEN** ve "yo" o "mi universidad" como destinatario de cada uno

#### Scenario: Otro periodo
- **GIVEN** un Becario con calendarios en dos periodos
- **WHEN** elige el periodo anterior
- **THEN** ve el historial de ese periodo

### Requirement: Pagos fallidos o devueltos con la acción esperada
Cuando un desembolso está Fallido o Devuelto, el sistema MUST resaltarlo y MUST mostrar el motivo y la acción esperada del Becario. (HU-49 FA-2)

#### Scenario: CA-49.2 Devuelto con acción
- **GIVEN** un desembolso Devuelto por cuenta inexistente
- **WHEN** el Becario consulta
- **THEN** ve el motivo y la acción de verificar sus datos de pago

### Requirement: Beca suspendida
Si la beca está Suspendida, el sistema MUST mostrar los desembolsos Detenidos, el motivo y lo que el Becario debe resolver. (HU-49 FA-3)

#### Scenario: CA-49.3 Suspendida
- **GIVEN** una beca Suspendida con desembolsos Detenidos
- **WHEN** el Becario consulta
- **THEN** ve sus desembolsos Detenidos, el motivo de la suspensión y lo que debe resolver

### Requirement: Sin calendario
Si la beca aún no tiene desembolsos programados, el sistema MUST informarlo y, si faltan los datos de pago o el compromiso aprobado, MUST indicar la acción correspondiente. (HU-49 FA-1)

#### Scenario: FA-1 Sin calendario
- **GIVEN** una beca sin desembolsos programados y un Becario sin datos de pago
- **WHEN** el Becario consulta
- **THEN** el sistema informa que los desembolsos aún no se han programado e indica que debe registrar sus datos de pago

### Requirement: Solo lo propio
El sistema MUST mostrar al Becario solo los desembolsos de su propia beca, a partir de la identidad del token de la sesión, y MUST negar el acceso en cualquier otro caso. (HU-49 FA-4, RNF de confidencialidad)

#### Scenario: CA-49.4 Solo lo propio
- **GIVEN** un Becario autenticado
- **WHEN** solicita los desembolsos de otra beca
- **THEN** el sistema le niega el acceso

#### Scenario: Sin sesión
- **GIVEN** una solicitud sin token
- **WHEN** se consulta el calendario
- **THEN** el sistema responde que la autenticación es requerida

### Requirement: Cálculo del estado financiero por programa
El sistema MUST generar por programa y periodo el presupuesto total, el comprometido, el desembolsado y el disponible, con las fórmulas: desembolsado = pagados menos devueltos; disponible = total − comprometido − desembolsado. MUST desglosar el comprometido por estado de beca y de desembolso, y MUST mostrar la cantidad de becas por estado, los montos liberados por revocación y los desembolsos Fallidos o Devueltos sin resolver, con la fecha y hora de corte. (RF-23, HU-50, RN-04, RN-05)

#### Scenario: CA-50.1 Cálculo
- **GIVEN** un programa con total 50.000, comprometido 20.000 y desembolsado 12.000
- **WHEN** se genera el reporte
- **THEN** muestra disponible 18.000 y el desglose del comprometido

#### Scenario: CA-50.2 Estados considerados
- **GIVEN** una beca Suspendida con 600 sin pagar y una Revocada que liberó 600
- **WHEN** se genera el reporte
- **THEN** el reporte cuenta los 600 de la suspendida como comprometidos y los 600 de la revocada como liberados

#### Scenario: CA-50.3 Devueltos
- **GIVEN** un desembolso Devuelto de 300
- **WHEN** se genera el reporte
- **THEN** no suma en desembolsado y aparece como pendiente de resolver

#### Scenario: Fecha y hora de corte
- **GIVEN** un reporte generado
- **WHEN** se muestra
- **THEN** indica la fecha y la hora de corte de las cifras

### Requirement: Criterios del reporte
El reporte MUST poder generarse para uno o todos los programas, para un periodo y, opcionalmente, filtrado por donante; el filtro por donante MUST mostrar solo los programas que financia ese donante y su aporte frente a lo desembolsado. (HU-50 FA-1, FA-3)

#### Scenario: FA-3 Filtrado por donante
- **GIVEN** un donante que financia dos de cinco programas
- **WHEN** el Administrador financiero filtra por ese donante
- **THEN** el reporte muestra solo esos dos programas y el aporte del donante frente a lo desembolsado

#### Scenario: FA-1 Sin datos
- **GIVEN** unos criterios sin aportes ni becas
- **WHEN** se solicita el reporte
- **THEN** el sistema lo informa y conserva los filtros

### Requirement: Exportación sin datos personales
El sistema MUST permitir exportar el reporte en CSV y PDF, con las mismas cifras en ambos y sin nombres, identificaciones ni datos socioeconómicos de becarios, y MUST pedir elegir el formato si no se eligió. (HU-50 FA-4, RN-22)

#### Scenario: CA-50.4 Exportación
- **GIVEN** un reporte generado
- **WHEN** se exporta en CSV y en PDF
- **THEN** ambos archivos contienen las mismas cifras y ningún nombre ni identificación de becario

#### Scenario: FA-4 Formato no elegido
- **GIVEN** un reporte listo para exportar
- **WHEN** se solicita la exportación sin elegir formato
- **THEN** el sistema pide elegir CSV o PDF

### Requirement: Generación en segundo plano
Si el reporte incluye todos los programas o varios periodos, el sistema MUST generarlo en segundo plano, informar "Generando reporte" y notificar al usuario cuando el archivo esté listo, sin afectar las operaciones de los demás usuarios. (HU-50 FA-2, RNF)

#### Scenario: CA-50.5 Segundo plano
- **GIVEN** un reporte de todos los programas y periodos
- **WHEN** se solicita
- **THEN** se genera en segundo plano y el usuario recibe aviso al terminar

#### Scenario: El reporte no bloquea las operaciones
- **GIVEN** un reporte grande en ejecución
- **WHEN** otro usuario confirma un desembolso
- **THEN** la confirmación responde con normalidad

### Requirement: Acceso por rol
El reporte MUST poder generarlo el Administrador financiero, la Dirección y el Coordinador responsable, todos con verificación en dos pasos; el Coordinador MUST ver solo sus programas. (RN-12, HU-50 FA-5)

#### Scenario: FA-5 Coordinador
- **GIVEN** un Coordinador responsable de un programa
- **WHEN** solicita el reporte de otro programa
- **THEN** se le niega el acceso

#### Scenario: Rol o sesión sin permiso
- **GIVEN** un Becario, un Miembro del comité, o un usuario sin verificación en dos pasos
- **WHEN** solicita el reporte
- **THEN** se le niega el acceso

### Requirement: Bitácora de la exportación
Cada exportación MUST quedar en la bitácora con el usuario, los criterios, el formato y la fecha de corte, mediante ReporteFinancieroExportado. (RN-03, HU-50 Bitácora)

#### Scenario: Registro de la exportación
- **GIVEN** una exportación en CSV
- **WHEN** se genera el archivo
- **THEN** la bitácora contiene ReporteFinancieroExportado con el usuario, los criterios, el formato y la fecha de corte

### Requirement: Comprobante de desembolso para auditoría externa
`Ascenso.Desembolsos` MUST exponer `GET /internos/auditoria/documentos/{documentoId}` protegido con rol `Integracion` (y `azp` igual a `DESEMBOLSOS_AUDITORIA_CLIENT_ID` si está configurada) para servir en PDF el `ComprobanteDeDesembolso` de pagos confirmados, con cuenta destino únicamente enmascarada y sin datos sensibles (RD-25, CA-72.4).

#### Scenario: Descarga de comprobante confirmado y pago devuelto
- **GIVEN** un desembolso con pago confirmado (en estado `Pagado` o posteriormente `Devuelto`)
- **WHEN** Reportería solicita `GET /internos/auditoria/documentos/{documentoId}` con JWT `Integracion` válido
- **THEN** responde `200 OK` con `application/pdf`, `Content-Disposition: attachment` y solo los últimos 4 dígitos enmascarados sin `NumeroCifrado` ni `TitularIdentificacion`

#### Scenario: Validación, autorización y desembolsos sin confirmar
- **GIVEN** `Guid.Empty`, un desembolso inexistente o sin pago confirmado (`Programado`, `Detenido`, `Fallido`) o una solicitud sin autorización válida
- **WHEN** se invoca `GET /internos/auditoria/documentos/{documentoId}`
- **THEN** responde `401`/`403` sin token o rol/`azp` válido, `400` para `Guid.Empty` y `404` cuando no existe comprobante confirmado

### Requirement: Entrega contable a Programas y soporte M2M en bus de eventos
En `docker-compose.yml`, `desembolsos` MUST configurar `DESEMBOLSOS_PROGRAMAS_EVENTOS_URL` por defecto hacia `http://programas:8080/internos/eventos`. Además, `PublicadorDeIntegracionHttp` MUST adjuntar JWT M2M cuando `DESEMBOLSOS_EVENTOS_CLIENT_ID` y `DESEMBOLSOS_EVENTOS_CLIENT_SECRET` estén configurados.

#### Scenario: Bus de eventos con y sin credenciales M2M
- **GIVEN** un evento en `desembolsos.outbox` despachado por `PublicadorDeIntegracionHttp`
- **WHEN** existen `DESEMBOLSOS_EVENTOS_CLIENT_ID` y `DESEMBOLSOS_EVENTOS_CLIENT_SECRET`
- **THEN** envía `Authorization: Bearer` obtenido por `client_credentials`
- **AND** si están vacíos continúa enviando sin cabecera para compatibilidad de transición
