## ADDED Requirements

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
