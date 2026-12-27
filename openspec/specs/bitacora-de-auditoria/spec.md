# bitacora-de-auditoria Specification

## Purpose

Registrar toda decisión del sistema con quién, cuándo, qué y por qué, sin posibilidad de alteración silenciosa, y permitir consultarla y exportarla (Área 6, HU-70 y HU-71).

## Requirements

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

### Requirement: Búsqueda en la bitácora
El sistema MUST permitir buscar en la bitácora por postulación o beca, persona, actor, tipo de acción, programa y rango de fechas, mostrando los registros completos (fecha y hora, actor y rol, acción, entidad, estado anterior y nuevo, justificación) en orden cronológico y en solo lectura. (RF-35, HU-71 pasos 1 a 4, CA-71.1 a CA-71.3)

#### Scenario: CA-71.1 Historia de una beca
- **GIVEN** una beca con otorgamiento, dos desembolsos y una suspensión
- **WHEN** la Dirección filtra la bitácora por esa beca
- **THEN** ve esos cuatro registros en orden con actor, fecha y justificación

#### Scenario: CA-71.2 Por actor
- **GIVEN** la bitácora con decisiones de varios usuarios
- **WHEN** la Dirección filtra por un Coordinador
- **THEN** ve solo las decisiones de ese Coordinador

#### Scenario: CA-71.3 Sin opciones de edición
- **GIVEN** la vista de la bitácora
- **WHEN** la Dirección abre un registro
- **THEN** no existe ninguna acción de edición ni de borrado

#### Scenario: Por rango de fechas y acción
- **GIVEN** registros de BecaSuspendida en marzo y abril de 2027
- **WHEN** la Dirección filtra por la acción BecaSuspendida y el rango del 2027-03-01 al 2027-03-31
- **THEN** ve solo las suspensiones de marzo

### Requirement: Sin resultados en la bitácora
Si ningún registro coincide con los filtros, el sistema MUST informarlo y conservar los filtros. (HU-71 FA-1)

#### Scenario: FA-1 Sin resultados
- **GIVEN** filtros sin registros que coincidan
- **WHEN** la Dirección busca
- **THEN** el sistema informa que no hay resultados y conserva los filtros

### Requirement: Alcance de la consulta de la bitácora
La Dirección MUST ver toda la bitácora; un Coordinador MUST ver solo los registros de sus programas; Administrador financiero, Miembro del comité, Postulante y Becario MUST recibir acceso denegado. La consulta MUST exigir una sesión verificada en dos pasos. (RN-12, HU-71 FA-2, FA-3, CA-71.4, CA-71.5)

#### Scenario: CA-71.4 Coordinador del programa A
- **GIVEN** un Coordinador responsable solo del programa A
- **WHEN** consulta la bitácora
- **THEN** no ve registros del programa B

#### Scenario: CA-71.5 Administrador financiero
- **GIVEN** un Administrador financiero
- **WHEN** intenta abrir la bitácora
- **THEN** el sistema le niega el acceso

#### Scenario: FA-3 Becario
- **GIVEN** un becario
- **WHEN** llama directamente al servicio de consulta de la bitácora
- **THEN** el servidor le niega el acceso

### Requirement: Exportar la bitácora
El sistema MUST permitir exportar el resultado de una búsqueda en CSV o PDF y MUST registrar cada exportación como BitacoraExportada con quién, cuándo y con qué filtros. (HU-71 paso 5)

#### Scenario: Exportación en CSV
- **GIVEN** una búsqueda por programa y rango de fechas
- **WHEN** la Dirección exporta en CSV
- **THEN** recibe el archivo con los registros del resultado
- **AND** la bitácora registra BitacoraExportada con sus filtros

### Requirement: Publicación de RegistroDeBitacora desde Administración
Por cada evento de dominio confirmado en `Ascenso.Administracion`, su unidad de trabajo MUST encolar en el outbox, en la misma transacción, un mensaje de tipo `RegistroDeBitacora` con el `eventoId` de origen, acción, agregado, actor, rol, instante y datos saneados (sin contraseñas, códigos OTP ni identificación), para su consolidación idempotente en `Ascenso.Reporteria`. (RF-35, HU-70, RN-03, RD-25)

#### Scenario: Decisión de Administración genera evento de dominio y RegistroDeBitacora en el outbox
- **GIVEN** una decisión confirmada en `Ascenso.Administracion` (como `PeriodoAcademicoCreado` o `UsuarioInternoCreado`)
- **WHEN** se confirma la unidad de trabajo
- **THEN** en `outbox` existen tanto el mensaje del evento de dominio como exactamente un mensaje `RegistroDeBitacora` con el mismo `eventoId` y los datos de la fila local

#### Scenario: Emisión de OTP no expone código en claro en RegistroDeBitacora
- **GIVEN** la emisión o validación de un código OTP en `Ascenso.Administracion`
- **WHEN** se guarda `RegistroDeBitacora` en el outbox
- **THEN** el contenido no incluye el código de 6 dígitos ni datos prohibidos por RD-25

### Requirement: Publicación de RegistroDeBitacora desde Comunicaciones
Por cada evento de dominio confirmado en `Ascenso.Comunicaciones`, `UnidadDeTrabajo` MUST encolar en la misma transacción un `MensajeDeOutbox` de tipo `RegistroDeBitacora` con el `eventoId` de origen, evento, agregado, actor, rol, instante y datos saneados. `DespachadorDeOutbox` MUST publicarlo externamente sin deserializarlo como evento de dominio local. (RF-35, HU-70, RN-03, RD-25)

#### Scenario: Decisión de Comunicaciones encola evento de dominio y RegistroDeBitacora
- **GIVEN** una decisión confirmada en `Ascenso.Comunicaciones` (como abrir una consulta o cambiar la política de comunicación)
- **WHEN** se confirma la unidad de trabajo
- **THEN** en `outbox` existen tanto el mensaje del evento de dominio como exactamente un mensaje `RegistroDeBitacora` con el mismo `eventoId` y los datos de la fila local

#### Scenario: DespachadorDeOutbox publica RegistroDeBitacora sin fallar deserialización local
- **GIVEN** un mensaje pendiente en `outbox` con `Tipo = "RegistroDeBitacora"`
- **WHEN** `DespachadorDeOutbox` lo procesa
- **THEN** lo envía a `IPublicadorDeIntegracion` sin intentar deserializarlo como evento de dominio y lo marca como procesado

### Requirement: Publicación de RegistroDeBitacora y multidestino de eventos desde Postulaciones

The system MUST deliver outbox integration events from `Ascenso.Postulaciones` to all destinations configured in `EVENTOS_DESTINOS` (with `POSTULACIONES_EVENTOS_DESTINO_URL` fallback) and emit a deterministic `RegistroDeBitacora` envelope to Reportería without duplicating rows in `postulaciones.outbox` or leaking socioeconomic data.

#### Scenario: PublicadorDeIntegracionHttp entrega a múltiples destinos y publica RegistroDeBitacora hacia Reportería
- **WHEN** `EVENTOS_DESTINOS` contiene varios receptores incluido Reportería y se despacha un evento del outbox
- **THEN** el evento de dominio se entrega a cada destino y hacia Reportería se envía además un sobre `RegistroDeBitacora` con `eventoId` determinista derivado de `mensaje.EventoId`

#### Scenario: El RegistroDeBitacora emitido desde Postulaciones omite datos socioeconómicos y mantiene outbox idempotente
- **WHEN** se envía `RegistroDeBitacora` para un evento de perfil o postulación
- **THEN** no se crea una segunda fila en `postulaciones.outbox` y el campo `datos` omite `ingresoFamiliar`, `integrantes`, `composicionFamiliar`, contraseñas, tokens y códigos OTP

### Requirement: Emisión de RegistroDeBitacora desde Evaluación hacia Reportería
Al despachar eventos de integración hacia un destino de Reportería (host con `reporteria` o `EVALUACION_BITACORA_DESTINO_URL`), `Ascenso.Evaluacion` MUST emitir además un sobre común `RegistroDeBitacora` con `eventoId` determinista derivado del mensaje de outbox y sin duplicar filas en `evaluacion.outbox`. Los campos sensibles RD-25 MUST eliminarse antes del envío.

#### Scenario: Consolidación hacia Reportería sin duplicar outbox
- **GIVEN** un evento confirmado en `evaluacion.bitacora` y `evaluacion.outbox` con destino `http://reporteria:8080/internos/eventos`
- **WHEN** el publicador HTTP despacha el mensaje
- **THEN** envía el evento de dominio y un `RegistroDeBitacora` con `eventoId` determinista, sin `identificacion`, contraseñas, tokens, OTP ni datos socioeconómicos
- **AND** `evaluacion.outbox` conserva una sola fila y otros destinos no reciben el sobre de bitácora

#### Scenario: Enrutamiento en Docker Compose
- **GIVEN** la configuración de `docker-compose.yml`
- **WHEN** se valida el archivo de Compose
- **THEN** `evaluacion` define `AREA7_AUTORIZACION_URL` y `EVENTOS_DESTINOS` con `comunicaciones` y `reporteria`
- **AND** `administracion` incluye `http://evaluacion:8080/internos/eventos` en `EVENTOS_DESTINOS`

### Requirement: Emisión de RegistroDeBitacora desde Programas hacia Reportería
Al despachar eventos hacia un destino cuyo host contiene `reporteria` o hacia `PROGRAMAS_BITACORA_DESTINO_URL`, `Ascenso.Programas` MUST emitir además un sobre común `RegistroDeBitacora` con `eventoId` determinista derivado del mensaje de outbox, sin duplicar filas en `programas.outbox` y eliminando campos sensibles RD-25.

#### Scenario: Consolidación hacia Reportería sin afectar otros destinos
- **GIVEN** un mensaje en `programas.outbox` despachado hacia `http://reporteria:8080/internos/eventos` y `http://comunicaciones:8080/internos/eventos`
- **WHEN** el publicador HTTP envía el evento
- **THEN** solo Reportería recibe adicionalmente `RegistroDeBitacora` con `eventoId` determinista y sin datos sensibles
- **AND** `programas.outbox` conserva una sola fila por evento

### Requirement: Exposición del contrato D8 de línea de tiempo consolidada de beca
`Ascenso.Reporteria` SHALL expose `GET /internos/becas/{becaId}/linea-de-tiempo` protected by `PoliticaServicioInterno` (audience `reporteria-api`) and optional `REPORTERIA_D8_CLIENT_ID` `azp` matching. Responses MUST follow the HU-61 D8 schema (`becaId`, `completa`, `registros[]`) ordered chronologically and MUST NOT expose `datos`, `justificacion`, `actorNombre`, or bank data (RD-25).

#### Scenario: Servicio autorizado obtiene línea de tiempo de la beca sin campos sensibles
- **WHEN** un cliente M2M autorizado con rol `Integracion` consulta `GET /internos/becas/{becaId}/linea-de-tiempo`
- **THEN** Reportería responde `200 OK` con `completa: true` y los registros ordenados por `OcurridoEn` y `Secuencia`, incluyendo solo los campos permitidos por D8

#### Scenario: Acceso denegado o identificador inválido en contrato D8
- **WHEN** la solicitud llega sin JWT (`401`), con rol humano o `azp` distinto de `REPORTERIA_D8_CLIENT_ID` (`403`), o con `becaId` igual a `Guid.Empty` (`400`)
- **THEN** Reportería rechaza la solicitud sin exponer registros de auditoría

### Requirement: Autenticación M2M en consultas de autorización de Reportería
`AutorizacionHttp` in `Ascenso.Reporteria` MUST attach OAuth2 `client_credentials` Bearer tokens using `REPORTERIA_ADMINISTRACION_CLIENT_ID` and `REPORTERIA_ADMINISTRACION_CLIENT_SECRET`, invalidating cached tokens on `401` and failing closed outside `Development` when credentials are missing.

#### Scenario: Consulta de autorización envía token M2M e invalida ante 401
- **WHEN** `AutorizacionHttp` consulta `/internos/autorizacion/contexto/{usuarioId}` y recibe `401` en el primer intento
- **THEN** Reportería envía el token Bearer obtenido de Keycloak, invalida la entrada de caché tras el `401` y renueva el token en la siguiente llamada

### Requirement: Actor legible en la bitácora
El registro de bitácora MUST identificar como actor a la persona que realizó la acción con su rol y su nombre cuando se conoce, incluso si el evento llega desde un proceso o servicio. Solo las decisiones de un proceso programado MUST usar actor "Sistema", y la pantalla de bitácora MUST cargar la primera página al abrirse. (HU-70, HU-71, HU-74, HU-77)

#### Scenario: Inicio de sesión con dos pasos
- **GIVEN** un Coordinador que inicia sesión con dos pasos
- **WHEN** Administración traduce el evento de Keycloak
- **THEN** la bitácora registra SesionIniciadaConDosPasos con el Coordinador como actor, con su nombre y su rol

#### Scenario: Acceso denegado informado por otro servicio
- **GIVEN** un Administrador financiero que consulta la bitácora sin permiso
- **WHEN** Reportería informa la denegación al Área 7
- **THEN** la bitácora registra AccesoDenegado con el Administrador financiero como actor, no con la cuenta de servicio

#### Scenario: Abrir la bitácora
- **GIVEN** la Dirección
- **WHEN** abre la pantalla de bitácora
- **THEN** ve la primera página de registros sin pulsar Buscar
