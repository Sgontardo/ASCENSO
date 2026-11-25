## ADDED Requirements

### Requirement: Registro de cada decisión
Por cada decisión o cambio de estado declarado en la línea "Bitácora" de las HU de todas las áreas, el sistema MUST agregar un registro con identificador, fecha y hora del servidor, actor, rol, acción, entidad afectada (tipo e identificador), estado anterior y nuevo, justificación cuando la HU la exige y datos relevantes. (RF-35, RN-03, HU-70 pasos 1 y 2, CA-70.1)

#### Scenario: CA-70.1 Revocación registrada
- **GIVEN** una beca Activa
- **WHEN** el Coordinador la revoca por información falsa
- **THEN** existe un registro con fecha y hora, el Coordinador, su rol, la acción BecaRevocada, la beca afectada, los estados Activa → Revocada y la causa

### Requirement: Acciones del sistema
Cuando la acción la ejecuta un proceso programado, el registro MUST tener como actor "Sistema" y el nombre del proceso. (HU-70 paso 2, CA-70.2)

#### Scenario: CA-70.2 Oferta expirada
- **GIVEN** una oferta Emitida cuya fecha límite pasó
- **WHEN** el proceso programado la expira
- **THEN** el registro tiene actor Sistema y el nombre del proceso de expiración de ofertas

### Requirement: Justificación obligatoria
Para las acciones cuya HU exige justificación, el sistema MUST rechazar la decisión si no trae justificación. (RN-03)

#### Scenario: Suspensión sin motivo
- **GIVEN** un Coordinador suspendiendo una beca
- **WHEN** confirma la suspensión sin motivo
- **THEN** el sistema no confirma la suspensión y pide el motivo

### Requirement: Decisión y registro juntos
El sistema MUST confirmar cada decisión y su registro de bitácora juntos, y MUST NOT confirmar una decisión cuyo registro no pudo guardarse. Cada decisión confirmada MUST tener exactamente un registro. (HU-70 paso 4, FA-1, CA-70.4)

#### Scenario: CA-70.4 Falla al guardar el registro
- **GIVEN** una falla al guardar el registro de una suspensión
- **WHEN** el Coordinador confirma la suspensión
- **THEN** la beca no queda Suspendida
- **AND** el Coordinador recibe un error para reintentar

#### Scenario: Un solo registro por decisión
- **GIVEN** una decisión confirmada
- **WHEN** se consulta la bitácora de esa entidad
- **THEN** existe exactamente un registro para esa decisión

### Requirement: Bitácora inmutable
El sistema MUST NOT permitir editar ni borrar registros de la bitácora a ningún rol, incluida la Dirección, por pantalla ni por API; cada intento MUST rechazarse y registrarse como IntentoDeAlteracionDeBitacora. (RN-03, RD-22, HU-70 FA-2, CA-70.3)

#### Scenario: CA-70.3 Dirección intenta editar
- **GIVEN** un registro de bitácora
- **WHEN** un usuario de Dirección intenta editarlo o borrarlo
- **THEN** el sistema lo rechaza
- **AND** queda un registro IntentoDeAlteracionDeBitacora con ese usuario

#### Scenario: FA-2 Intento por API
- **GIVEN** un registro de bitácora
- **WHEN** un usuario llama directamente al servicio para borrarlo
- **THEN** el servidor lo rechaza
- **AND** queda un registro IntentoDeAlteracionDeBitacora

### Requirement: Integridad verificable
Cada registro MUST incluir un resumen criptográfico encadenado con el del registro anterior. Un proceso diario MUST verificar la cadena y, si un resumen no coincide, MUST alertar a la Dirección con el registro afectado y registrar IntegridadDeBitacoraComprometida. (HU-70 paso 3, FA-3, CA-70.5)

#### Scenario: CA-70.5 Alteración directa en la base de datos
- **GIVEN** un registro modificado directamente en la base de datos
- **WHEN** corre la verificación diaria de integridad
- **THEN** la Dirección recibe una alerta con el registro afectado
- **AND** se registra IntegridadDeBitacoraComprometida

#### Scenario: Cadena íntegra
- **GIVEN** una bitácora sin alteraciones
- **WHEN** corre la verificación diaria de integridad
- **THEN** no se envía ninguna alerta

### Requirement: Datos sensibles en la bitácora
Los datos del registro MUST NOT incluir ingreso familiar, composición familiar, contraseñas, secretos del segundo factor ni códigos de un solo uso, y los números de cuenta MUST aparecer solo con sus últimos 4 dígitos. (HU-70 paso 2, RD-25)

#### Scenario: Cambio de datos de pago
- **GIVEN** un becario que cambia su cuenta a una terminada en 4821
- **WHEN** se registra DatosDePagoModificados
- **THEN** el registro muestra la cuenta como terminada en 4821 sin el número completo
