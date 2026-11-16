# Spec Delta: bitacora-de-auditoria

## Purpose

Registrar de forma permanente e inalterable quién tomó cada decisión sobre un postulante, becario, usuario o configuración, cuándo y por qué, y permitir consultarla según el rol (RF-35, RNF de trazabilidad; HU-70, HU-71).

## ADDED Requirements

### Requirement: Registro de cada decisión
Por cada decisión o cambio de estado declarado en la línea "Bitácora" de las HU de todas las áreas, el sistema MUST agregar un registro con fecha y hora del servidor, actor, rol, acción, entidad afectada, estado anterior y nuevo, justificación cuando la HU la exige y datos relevantes. (RF-35, CA-70.1)

#### Scenario: Revocación registrada
- **GIVEN** una beca Activa
- **WHEN** el Coordinador la revoca por información falsa
- **THEN** existe un registro con fecha y hora, el Coordinador, su rol, la acción BecaRevocada, la beca afectada, los estados Activa → Revocada y la causa

### Requirement: Acciones del sistema
Cuando la acción la ejecuta un proceso programado, el registro MUST tener como actor "Sistema" y el nombre del proceso. (CA-70.2)

#### Scenario: Oferta expirada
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
El sistema MUST confirmar cada decisión y su registro de bitácora juntos, y MUST NOT confirmar una decisión cuyo registro no pudo guardarse. (HU-70 FA-1, CA-70.4)

#### Scenario: Falla al guardar el registro
- **GIVEN** una falla al guardar el registro de una suspensión
- **WHEN** el Coordinador confirma la suspensión
- **THEN** la beca no queda Suspendida
- **AND** el Coordinador recibe un error para reintentar

#### Scenario: Un solo registro por decisión
- **GIVEN** una decisión confirmada
- **WHEN** se consulta la bitácora de esa entidad
- **THEN** existe exactamente un registro para esa decisión

### Requirement: Bitácora inmutable
El sistema MUST NOT permitir editar ni borrar registros de la bitácora a ningún rol, incluida la Dirección, por pantalla ni por API; cada intento MUST rechazarse y registrarse como IntentoDeAlteracionDeBitacora. (RN-03, RD-22, CA-70.3)

#### Scenario: Dirección intenta editar
- **GIVEN** un registro de bitácora
- **WHEN** un usuario de Dirección intenta editarlo o borrarlo
- **THEN** el sistema lo rechaza
- **AND** queda un registro IntentoDeAlteracionDeBitacora con ese usuario

### Requirement: Integridad verificable
Cada registro MUST incluir un resumen criptográfico encadenado con el del registro anterior, y un proceso diario MUST verificar la cadena y alertar a la Dirección con el registro afectado si no coincide. (HU-70 paso 3, FA-3, CA-70.5)

#### Scenario: Alteración directa en la base de datos
- **GIVEN** un registro modificado directamente en la base de datos
- **WHEN** corre la verificación diaria de integridad
- **THEN** la Dirección recibe una alerta con el registro afectado
- **AND** se registra IntegridadDeBitacoraComprometida

### Requirement: Datos sensibles en la bitácora
Los datos del registro MUST NOT incluir ingreso familiar, composición familiar, contraseñas, secretos del segundo factor ni códigos de un solo uso, y los números de cuenta MUST aparecer solo con sus últimos 4 dígitos. (HU-70 paso 2, RD-25)

#### Scenario: Cambio de datos de pago
- **GIVEN** un becario que cambia su cuenta a una terminada en 4821
- **WHEN** se registra DatosDePagoModificados
- **THEN** el registro muestra la cuenta como terminada en 4821 sin el número completo

### Requirement: Búsqueda en la bitácora
El sistema MUST permitir buscar en la bitácora por postulación o beca, persona, actor, tipo de acción, programa y rango de fechas, mostrando los registros completos en orden cronológico y en solo lectura. (HU-71, CA-71.1 a CA-71.3)

#### Scenario: Historia de una beca
- **GIVEN** una beca con otorgamiento, dos desembolsos y una suspensión
- **WHEN** la Dirección filtra la bitácora por esa beca
- **THEN** ve esos cuatro registros en orden con actor, fecha y justificación

#### Scenario: Por actor
- **GIVEN** la bitácora con decisiones de varios usuarios
- **WHEN** la Dirección filtra por un Coordinador
- **THEN** ve solo las decisiones de ese Coordinador

#### Scenario: Sin opciones de edición
- **GIVEN** la vista de la bitácora
- **WHEN** la Dirección abre un registro
- **THEN** no existe ninguna acción de edición ni de borrado

#### Scenario: Sin resultados
- **GIVEN** filtros sin registros que coincidan
- **WHEN** la Dirección busca
- **THEN** el sistema informa que no hay resultados y conserva los filtros

### Requirement: Alcance de la consulta de la bitácora
La Dirección MUST ver toda la bitácora; un Coordinador MUST ver solo los registros de sus programas; Administrador financiero, Miembro del comité, Postulante y Becario MUST recibir acceso denegado. (HU-71 FA-2, FA-3, CA-71.4, CA-71.5)

#### Scenario: Coordinador del programa A
- **GIVEN** un Coordinador responsable solo del programa A
- **WHEN** consulta la bitácora
- **THEN** no ve registros del programa B

#### Scenario: Administrador financiero
- **GIVEN** un Administrador financiero
- **WHEN** intenta abrir la bitácora
- **THEN** el sistema le niega el acceso

### Requirement: Exportar la bitácora
El sistema MUST permitir exportar el resultado de una búsqueda en CSV o PDF y MUST registrar cada exportación como BitacoraExportada con quién, cuándo y filtros. (HU-71 paso 5)

#### Scenario: Exportación en CSV
- **GIVEN** una búsqueda por programa y rango de fechas
- **WHEN** la Dirección exporta en CSV
- **THEN** recibe el archivo
- **AND** la bitácora registra BitacoraExportada con sus filtros
