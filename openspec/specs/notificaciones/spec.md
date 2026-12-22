# notificaciones Specification

## Purpose

Avisar a cada actor de los hitos del proceso de becas por la plataforma, el correo y, si el programa lo activa, SMS, sin bloquear la operación que los origina (Área 6, HU-62 y HU-64).

## Requirements

### Requirement: Notificación por cada hito del catálogo
Por cada evento del catálogo de notificaciones publicado por las Áreas 1 a 5 y 7, el sistema MUST crear una notificación para cada destinatario que el catálogo define para ese evento, ligada al evento de origen. Un evento que no está en el catálogo MUST NOT generar notificaciones. (RF-29, HU-62 paso 1)

#### Scenario: Documento rechazado genera notificación al postulante
- **GIVEN** una postulación En verificación de la postulante Ana
- **WHEN** el Coordinador rechaza su constancia de ingresos con el motivo "ilegible" y fecha límite de subsanación 2026-12-10
- **THEN** el sistema crea una notificación para Ana del tipo "Documento rechazado", ligada a ese evento

#### Scenario: Evento con varios destinatarios
- **GIVEN** una beca Activa
- **WHEN** se revoca la beca
- **THEN** el sistema crea una notificación para el Becario, otra para el Administrador financiero y otra para la Dirección

#### Scenario: Evento fuera del catálogo
- **GIVEN** un evento que no está en el catálogo de notificaciones, como PresupuestoReservado
- **WHEN** el evento llega al Área 6
- **THEN** no se crea ninguna notificación

### Requirement: Contenido de la notificación
Cada notificación MUST indicar qué ocurrió, la acción esperada de la persona (o "Ninguna" de forma explícita), la fecha límite si la acción la tiene y un enlace a la pantalla correspondiente. Una acción con fecha límite MUST NOT tener como descripción "Ninguna". Las notificaciones MUST NOT incluir datos socioeconómicos. (RF-29, RD-27, CA-62.1)

#### Scenario: CA-62.1 Notificación con acción y fecha límite
- **GIVEN** un documento rechazado con motivo "ilegible" y fecha límite 2026-12-10
- **WHEN** la postulante recibe el correo de la notificación
- **THEN** el correo indica qué documento se rechazó, el motivo, la acción esperada "reemplazarlo", la fecha límite 2026-12-10 y el enlace a la postulación

#### Scenario: Notificación sin acción esperada
- **GIVEN** un desembolso confirmado como Pagado
- **WHEN** el becario recibe la notificación
- **THEN** la notificación indica el desembolso realizado y la acción esperada "Ninguna"

#### Scenario: Sin datos socioeconómicos
- **GIVEN** una postulación declarada No elegible
- **WHEN** se crea la notificación para el postulante
- **THEN** la notificación no incluye ingresos, composición del hogar ni otros datos socioeconómicos

### Requirement: Canales de entrega
El sistema MUST entregar cada notificación por correo electrónico y en el centro de notificaciones de la plataforma. Si el programa del caso tiene otro canal activado, MUST entregarla también por ese canal. (RF-29, HU-62 FA-3)

#### Scenario: Canal mínimo
- **GIVEN** un programa sin canales adicionales
- **WHEN** se crea una notificación para un becario de ese programa
- **THEN** se envía por correo
- **AND** aparece en su centro de notificaciones

#### Scenario: FA-3 Canal adicional del programa
- **GIVEN** un programa con SMS activado
- **WHEN** se crea una notificación para un becario de ese programa
- **THEN** se envía por correo y por SMS
- **AND** aparece en su centro de notificaciones

### Requirement: Envío en segundo plano
El sistema MUST procesar los envíos en segundo plano, de modo que la operación que originó el evento termine sin esperar el envío y los demás usuarios no perciban lentitud, aun cuando un hito genere miles de notificaciones. (RF-29, HU-62 FA-2, CA-62.2)

#### Scenario: CA-62.2 Cierre de ciclo masivo
- **GIVEN** un ciclo con 5.000 postulaciones
- **WHEN** el ciclo se cierra y se generan 5.000 notificaciones
- **THEN** el cierre termina sin esperar los envíos
- **AND** las pantallas de los demás usuarios responden con normalidad mientras se envían por lotes

#### Scenario: FA-2 Operación de origen sin espera
- **GIVEN** un Coordinador que rechaza un documento
- **WHEN** confirma el rechazo
- **THEN** el rechazo queda guardado y la pantalla responde sin esperar el envío del correo

### Requirement: Falla de envío sin reversión
Una falla de envío MUST NOT revertir ni modificar el hecho que originó la notificación. El sistema MUST reintentar el envío por correo hasta 3 veces (configurable), MUST registrar el error y, al agotar los reintentos, MUST dejar la notificación Fallida y visible en la plataforma. Cada envío exitoso y cada falla definitiva MUST quedar en el registro técnico como NotificacionEnviada o NotificacionFallida. (RD-20, HU-62 FA-1, CA-62.3)

#### Scenario: CA-62.3 y FA-1 Correo que rebota
- **GIVEN** un documento rechazado cuyo correo de notificación rebota
- **WHEN** el sistema agota los 3 reintentos
- **THEN** el documento sigue Rechazado
- **AND** la notificación queda Fallida, con el error registrado y visible en el centro de notificaciones del postulante
- **AND** se registra NotificacionFallida en el registro técnico

#### Scenario: Falla temporal que se recupera
- **GIVEN** una notificación cuyo primer envío por correo falla por una caída temporal del proveedor
- **WHEN** el segundo intento tiene éxito
- **THEN** la notificación queda Enviada
- **AND** el intento fallido queda registrado
- **AND** se registra NotificacionEnviada en el registro técnico

#### Scenario: Reintentos configurables
- **GIVEN** el máximo de reintentos configurado en 5
- **WHEN** el correo de una notificación falla 3 veces
- **THEN** la notificación sigue Pendiente y el sistema vuelve a intentarlo

### Requirement: Destinatario sin correo válido
Si el destinatario no tiene un correo válido, el sistema MUST dejar la notificación solo en la plataforma y MUST avisar al Coordinador del programa del caso. (HU-62 FA-4)

#### Scenario: FA-4 Postulante sin correo válido
- **GIVEN** un postulante cuyo correo registrado es inválido
- **WHEN** se genera una notificación para él
- **THEN** la notificación aparece solo en su centro de notificaciones
- **AND** el Coordinador del programa recibe un aviso

### Requirement: Sin notificaciones duplicadas
El sistema MUST crear a lo sumo una notificación por evento de origen, destinatario y tipo, aunque el mismo evento llegue más de una vez. (RD-26, HU-62 FA-5, CA-62.5)

#### Scenario: CA-62.5 y FA-5 Evento recibido dos veces
- **GIVEN** el evento DesembolsoPagado con identificador E1 ya procesado
- **WHEN** el evento E1 llega de nuevo
- **THEN** el becario sigue teniendo una sola notificación de ese desembolso

#### Scenario: Mismo destinatario con eventos distintos
- **GIVEN** dos desembolsos distintos de la misma beca
- **WHEN** se registra DesembolsoPagado para cada uno
- **THEN** el becario tiene dos notificaciones, una por cada desembolso

### Requirement: Notificación en tiempo real
Si el destinatario tiene una sesión abierta, la notificación MUST aparecer en su centro de notificaciones sin que recargue la página. (RNF actualizaciones en tiempo real, CA-62.4)

#### Scenario: CA-62.4 Becario conectado
- **GIVEN** un becario con la plataforma abierta
- **WHEN** se registra un DesembolsoPagado de su beca
- **THEN** la notificación aparece en su pantalla sin recargar

#### Scenario: Destinatario sin sesión abierta
- **GIVEN** un becario sin sesión abierta
- **WHEN** se crea una notificación para él
- **THEN** la notificación lo espera en su centro de notificaciones la próxima vez que entra, entre las no leídas

### Requirement: Estado de la notificación
El sistema MUST registrar el estado de cada notificación como Pendiente, Enviada, Fallida o Leída, y MUST marcarla Leída cuando su destinatario la abre. Solo el destinatario MUST poder ver y marcar como leída su notificación. (HU-62 pasos 2 a 6)

#### Scenario: Notificación leída
- **GIVEN** una notificación Enviada
- **WHEN** su destinatario la abre en el centro de notificaciones
- **THEN** la notificación queda Leída

#### Scenario: Notificación Fallida abierta en la plataforma
- **GIVEN** una notificación Fallida por correo
- **WHEN** su destinatario la abre en el centro de notificaciones
- **THEN** la notificación queda Leída

#### Scenario: Solo el destinatario la ve
- **GIVEN** una notificación de la becaria Luisa
- **WHEN** otro becario intenta abrirla
- **THEN** el sistema le niega el acceso

### Requirement: Aviso de asignaciones al comité
Al registrarse una o varias asignaciones de evaluadores, el sistema MUST enviar a cada evaluador un único aviso por lote con el programa, el ciclo, la cantidad de postulaciones asignadas, la fecha límite de revisión y el enlace a su bandeja. El aviso MUST NOT incluir datos socioeconómicos ni nombres de postulantes. (RF-31, HU-64 paso 1, CA-64.1)

#### Scenario: CA-64.1 Ocho asignaciones en un lote
- **GIVEN** un ciclo con fecha límite de revisión 2026-11-30
- **WHEN** el Coordinador asigna 8 postulaciones a la evaluadora Marta en un mismo lote
- **THEN** Marta recibe un solo correo con la cantidad 8 y la fecha límite 2026-11-30
- **AND** el correo no contiene datos socioeconómicos ni nombres de postulantes

#### Scenario: Un lote con varios evaluadores
- **GIVEN** un lote que asigna 5 postulaciones a Marta y 3 a Luis
- **WHEN** se registran las asignaciones
- **THEN** Marta recibe un aviso con la cantidad 5 y Luis otro con la cantidad 3

### Requirement: Aviso al evaluador sustituto
Cuando una postulación se reasigna a un evaluador sustituto, el sistema MUST enviarle su propio aviso con la fecha límite de revisión. (HU-64 FA-2)

#### Scenario: FA-2 Evaluador sustituto
- **GIVEN** una postulación reasignada por conflicto de interés
- **WHEN** se asigna al evaluador sustituto
- **THEN** el sustituto recibe su propio aviso con la fecha límite de revisión

### Requirement: Política CORS con credenciales para SignalR en Comunicaciones
La política CORS de `Ascenso.Comunicaciones` para los orígenes permitidos del portal MUST autorizar credenciales (`Access-Control-Allow-Credentials: true`) y los encabezados `Authorization`, `Content-Type`, `X-Correlation-Id`, `X-Requested-With` y `X-SignalR-User-Agent` en `/hubs/notificaciones` y `/hubs/consultas`, y MUST NOT habilitar orígenes no autorizados. (RF-29, RF-32, CA-62.4, CA-65.2)

#### Scenario: Preflight CORS desde el origen del portal hacia un hub
- **GIVEN** el origen permitido `http://localhost:3000`
- **WHEN** el navegador envía `OPTIONS /hubs/notificaciones/negotiate` o `OPTIONS /hubs/consultas/negotiate` con encabezados SignalR
- **THEN** la respuesta incluye `Access-Control-Allow-Origin: http://localhost:3000`, `Access-Control-Allow-Credentials: true` y permite los encabezados solicitados

#### Scenario: Origen no autorizado rechazado en CORS
- **GIVEN** un origen externo no incluido en `Cors:OrigenesPermitidos`
- **WHEN** envía una solicitud preflight CORS hacia un hub
- **THEN** la respuesta no incluye `Access-Control-Allow-Origin` ni autoriza credenciales

### Requirement: Resolución HTTP de contactos de usuarios internos en Administración
Fuera del modo simulado de `Development`, `Ascenso.Comunicaciones` MUST resolver destinatarios de tipo `Usuario` con `GET /internos/usuarios/{id}/contacto`, JWT M2M (`comunicaciones-administracion`) y caché corta configurable. Un `404` MUST devolver lista vacía sin cachear; fallos `401`/`403`/`5xx` o timeout MUST devolver `Integracion.DirectorioDeDestinatariosNoDisponible`. El modo simulado MUST rechazarse fuera de `Development`. (RF-29, HU-62, RD-25)

#### Scenario: Contacto de usuario resuelto por HTTP con JWT M2M y caché corta
- **GIVEN** un cliente configurado con `COMUNICACIONES_ADMINISTRACION_URL`, credenciales M2M y caché corta basada en `IReloj`
- **WHEN** se resuelve el mismo `Usuario` dos veces dentro del TTL y una tercera vez después de expirar
- **THEN** las llamadas envían `Authorization: Bearer` con token de `client_credentials`, la segunda consulta reutiliza la caché sin llamar a HTTP y la tercera vuelve a consultar Administración

#### Scenario: Usuario inexistente devuelve lista vacía sin bloquear reintentos
- **GIVEN** que Administración responde `404 Not Found` para un `usuarioId`
- **WHEN** se resuelve ese destinatario
- **THEN** el adaptador devuelve éxito con lista vacía y no cachea el resultado negativo

#### Scenario: Error HTTP o timeout devuelve error de integración para reintentar
- **GIVEN** que Administración responde `401`, `403`, `500` o excede el timeout
- **WHEN** se resuelve un destinatario `Usuario`
- **THEN** el adaptador devuelve `Integracion.DirectorioDeDestinatariosNoDisponible` sin cachear el error para que el evento permanezca reintentable en la bandeja

#### Scenario: Directorio simulado se rechaza al arrancar fuera de Development
- **GIVEN** el entorno `Production` con `DirectorioDeDestinatarios:UsarSimulado=true`
- **WHEN** arranca `Ascenso.Comunicaciones.Api`
- **THEN** el arranque falla con excepción impidiendo usar contactos simulados

### Requirement: Notificaciones de integridad de bitácora, gestión de usuarios y eventos de desembolsos
`CatalogoDeNotificaciones` MUST traducir `IntegridadDeBitacoraComprometida` (a `Direccion`), `UsuarioDesactivado` y `PermisosDeUsuarioCambiados` (al usuario afectado), y `DatosDePagoRegistrados`, `ReporteFinancieroListo` y `DesembolsoReprogramado` del Área 4, respetando RD-25 (sin datos socioeconómicos, sin cuentas completas y sin URLs firmadas). (RF-29, HU-40, HU-44, HU-50, HU-70, HU-75)

#### Scenario: IntegridadDeBitacoraComprometida alerta a la Dirección con secuencia y motivo
- **GIVEN** un evento `IntegridadDeBitacoraComprometida` con `secuencia` (entero largo), `registroAfectadoId` y `motivo`
- **WHEN** `CatalogoDeNotificaciones` traduce el evento
- **THEN** crea una notificación para el rol `Direccion` indicando la secuencia, el registro afectado, el motivo y el enlace `/auditoria/bitacora`

#### Scenario: UsuarioDesactivado y PermisosDeUsuarioCambiados notifican al usuario afectado
- **GIVEN** eventos `UsuarioDesactivado` y `PermisosDeUsuarioCambiados` publicados por Administración
- **WHEN** `CatalogoDeNotificaciones` los traduce
- **THEN** genera notificaciones para el `usuarioId` afectado indicando el motivo o el nuevo tipo y alcance vigente desde la siguiente operación

#### Scenario: DatosDePagoRegistrados notifica al becario solo últimos 4 dígitos y avisa a Finanzas si es tercero
- **GIVEN** un evento `DatosDePagoRegistrados` con `ultimosCuatro` y `titularTerceroConfirmado`
- **WHEN** `CatalogoDeNotificaciones` lo traduce
- **THEN** notifica al becario únicamente los últimos 4 dígitos y, solo si `titularTerceroConfirmado` es `true`, emite además un aviso a `AdministradorFinanciero`

#### Scenario: ReporteFinancieroListo y DesembolsoReprogramado notifican sin URL firmada ni datos sensibles
- **GIVEN** eventos `ReporteFinancieroListo` y `DesembolsoReprogramado` del Área 4
- **WHEN** `CatalogoDeNotificaciones` los traduce
- **THEN** notifica al solicitante el formato, fecha de corte y enlace interno (sin URL firmada) y al becario el monto, moneda y nueva fecha programada

### Requirement: Agrupación de avisos al comité por loteId con respaldo por ventana
Al recibir `EvaluadorAsignado`, `Ascenso.Comunicaciones` MUST agrupar los avisos al evaluador por `loteId` cuando el evento lo incluya, enviando un aviso independiente por cada lote sin mezclar lotes distintos; si `loteId` es nulo, MUST aplicar el respaldo por ventana de 1 minuto. Quitar una evaluación antes del aviso MUST descontarla de su lote. (RF-31, HU-64, CA-64.1)

#### Scenario: Dos lotes distintos en la misma ventana generan dos avisos separados
- **GIVEN** un evaluador que recibe asignaciones con `loteId` A y asignaciones con `loteId` B dentro del mismo minuto
- **WHEN** ambos lotes cumplen la ventana de cierre y corre el trabajo del comité
- **THEN** el evaluador recibe un aviso independiente para el lote A con su cantidad y otro aviso independiente para el lote B con su cantidad

#### Scenario: Múltiples evaluaciones con el mismo loteId generan un único aviso agrupado
- **GIVEN** un evaluador que recibe 8 eventos `EvaluadorAsignado` con el mismo `loteId`
- **WHEN** el lote cumple la ventana de cierre
- **THEN** el evaluador recibe exactamente un aviso con la cantidad 8 y la fecha límite

#### Scenario: Eventos sin loteId mantienen el respaldo de ventana de 1 minuto
- **GIVEN** eventos `EvaluadorAsignado` sin `loteId` recibidos dentro del mismo minuto
- **WHEN** transcurre la ventana de 1 minuto sin nuevas asignaciones
- **THEN** se envía un único aviso agrupado por el respaldo de ventana

#### Scenario: Evaluación quitada antes del aviso se descuenta de su lote pendiente
- **GIVEN** un lote pendiente con 3 evaluaciones asignadas sin avisar
- **WHEN** llega `EvaluacionAnulada` o `EvaluacionEnviada` para una de ellas antes de cerrarse el aviso
- **THEN** el aviso del lote se envía con cantidad 2 y si se quitan todas no se envía aviso

### Requirement: Notificaciones de seguimiento académico y renovación del Área 5
`CatalogoDeNotificaciones` MUST traducir `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`, `RenovacionSolicitada`, `RenovacionAprobada` y `ReservaDePresupuestoRechazada` hacia el becario, coordinador o Dirección según corresponda, omitiendo siempre `promedio`. `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` MUST NOT generar notificación directa. (RF-29, HU-62, RD-25)

#### Scenario: Eventos de reporte académico notifican sin exponer promedio
- **GIVEN** eventos `ReporteAcademicoRecibido` y `ReporteAcademicoTardio` que traen un campo `promedio`
- **WHEN** `CatalogoDeNotificaciones` los traduce
- **THEN** notifica al becario (recibido) y al coordinador (tardío) sin incluir el valor ni el texto del promedio en la notificación

#### Scenario: ReporteAcademicoCertificadoPorUniversidad informa condiciones pendientes si existen
- **GIVEN** un evento `ReporteAcademicoCertificadoPorUniversidad` con lista `pendientes` no vacía y con `pendientes` vacía
- **WHEN** `CatalogoDeNotificaciones` lo traduce
- **THEN** notifica al becario la certificación universitaria sin `promedio` y solo solicita revisar condiciones pendientes cuando la lista no está vacía

#### Scenario: RenovacionSolicitada, RenovacionAprobada y ReservaDePresupuestoRechazada notifican a sus destinatarios
- **GIVEN** eventos `RenovacionSolicitada` (con `informarADireccion`), `RenovacionAprobada` y `ReservaDePresupuestoRechazada`
- **WHEN** `CatalogoDeNotificaciones` los traduce
- **THEN** notifica al becario, coordinador y/o Dirección según los indicadores del evento, incluyendo el motivo en el rechazo presupuestario

#### Scenario: Aperturas de reporte y ventana de renovación no generan notificación directa
- **GIVEN** eventos `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta`
- **WHEN** se consulta `CatalogoDeNotificaciones.Conoce` y `Traducir`
- **THEN** ambos eventos devuelven no conocidos y no generan notificaciones directas

### Requirement: Entrega de notificaciones por canal SMS cuando el programa lo activa

The system MUST create and dispatch an additional SMS delivery alongside email and platform notifications when the notification's program is enabled via `NOTIFICACIONES_PROGRAMAS_CON_SMS` or `Notificaciones:ProgramasConSms`, validating the phone number at send time so missing phones do not drop the platform notification or email.

#### Scenario: Entrega por correo y SMS para un programa con SMS habilitado
- **WHEN** se genera una notificación para un programa incluido en `NOTIFICACIONES_PROGRAMAS_CON_SMS` y el destinatario tiene correo y teléfono válidos
- **THEN** se crean las entregas de `Correo` y `Sms`, ambos canales se despachan correctamente y la notificación permanece visible en la plataforma (HU-62 FA-3)

#### Scenario: Envío SMS por webhook HTTP o respaldo en log sin credenciales
- **WHEN** `SMS_WEBHOOK_URL` está configurada
- **THEN** `CanalSmsHttp` envía una petición `POST` JSON `{ telefono, mensaje }` (con `Authorization: Bearer {SMS_API_KEY}` si existe clave); cuando `SMS_WEBHOOK_URL` está vacía, `CanalSmsEnLog` registra la simulación sin exponer datos sensibles ni el número completo

#### Scenario: Falla de SMS por destinatario sin teléfono sin perder plataforma ni correo
- **WHEN** una notificación de un programa con SMS habilitado se intenta enviar a un destinatario con `Telefono` nulo o inválido
- **THEN** la creación conserva la entrega `Sms` (compatibilidad con el dominio), `CanalDeSms` falla con `Integracion.SmsSinTelefono` siguiendo la política de reintentos y la notificación de plataforma y el correo continúan operando normalmente

### Requirement: Resolución HTTP real de contactos de postulantes, becarios y responsables de programa
`DirectorioDeDestinatariosHttp` in `Ascenso.Comunicaciones` SHALL resolve `Postulante` and `Becario` via Area 1 (`GET /internos/personas/{personaId}/contacto`), `TitularDeBeca` via local projections (`ExpedienteConocido` / `BecaVigenteParaPlazos`), and `CoordinadorDelPrograma` via Area 3 (`GET /internos/programas/{programaId}/responsables`) using M2M tokens and short cache keyed by `(Clase, Id)`.

#### Scenario: Contacto de postulante, becario y responsables se resuelve con caché por clase
- **WHEN** Comunicaciones resuelve destinatarios `Postulante`, `Becario` (con proyección local de `personaId` o respaldo de `CuentaDeBecario`) y `CoordinadorDelPrograma`
- **THEN** consulta los endpoints reales de Áreas 1 y 3 con JWT M2M, mapea los contactos y los cachea por `(Clase, Id)` sin mezclar entradas entre clases

#### Scenario: Errores HTTP o 404 no se cachean y preservan el reintento de la bandeja
- **WHEN** Área 1 o Área 3 responde `404` o un error (`401`, `403`, `5xx`, timeout o JSON inválido)
- **THEN** un `404` retorna lista vacía sin cachear y cualquier error retorna `Integracion.DirectorioDeDestinatariosNoDisponible` sin cachear

### Requirement: Plantillas de notificación para los 11 eventos adicionales del Área 5
`CatalogoDeNotificaciones` in `Ascenso.Comunicaciones` SHALL translate `ConsecuenciaDescartada`, `RenovacionRechazada`, `RenovacionNoSolicitada`, `SolicitudTardiaAutorizada`, `AvisoDeConclusion`, `BecaConcluida`, `PausaSolicitada`, `SolicitudDePausaRetirada`, `PausaAprobada`, `PausaRechazada`, and `PausaNoAplicada` aligned with `GestionDeBecas` payloads and RD-25.

#### Scenario: Eventos de consecuencias, conclusión y pausas generan avisos sin datos sensibles
- **WHEN** Comunicaciones procesa cualquiera de los 11 eventos con el payload emitido por `TraductorDeEventosDeOutbox` o `AvanceDeConclusion` (incluido `SolicitudTardiaAutorizada` sin `becarioId`)
- **THEN** crea las notificaciones para los destinatarios correspondientes (usando `TitularDeBeca` cuando falta `becarioId`) y omite `promedio`, `obtenido` y `justificacion` interna al becario
