# seguimiento Specification

## Purpose

TBD - created by archiving change area5-primera-etapa-receptor-otorgamiento. Update Purpose after archive.

## Requirements

### Requirement: Otorgamiento de la beca al recibir OfertaAceptada
El sistema MUST crear una beca en estado Otorgada al recibir `OfertaAceptada` desde Programas con el mismo `becaId`, registrando `BecaOtorgada` con su universidad y periodo. Si `exigeCompromiso = false`, la beca MUST pasar de inmediato a Activa y registrar `BecaActivada`. Repetir el evento o la oferta MUST NOT crear otra beca ni duplicar eventos. (INV-BEC-13, INV-BEC-14, RN-03)

#### Scenario: Oferta aceptada de un programa con compromiso obligatorio
- **GIVEN** un evento `OfertaAceptada` de un programa con `exigeCompromiso = true` y un `becaId` asignado
- **WHEN** Gestión de la Beca recibe el evento en el receptor de integración
- **THEN** se crea una beca en estado Otorgada con ese mismo `becaId`
- **AND** se registra `BecaOtorgada` en bitácora y outbox con su universidad y su periodo
- **AND** la beca no pasa a Activa todavía

#### Scenario: Oferta aceptada de un programa sin compromiso obligatorio
- **GIVEN** un evento `OfertaAceptada` de un programa con `exigeCompromiso = false` y un `becaId` asignado
- **WHEN** Gestión de la Beca recibe el evento en el receptor de integración
- **THEN** la beca queda en estado Activa de inmediato con ese mismo `becaId` y 1 periodo cubierto
- **AND** se registran `BecaOtorgada` y `BecaActivada` con versiones de estado crecientes

#### Scenario: Recepción repetida de OfertaAceptada
- **GIVEN** una beca ya creada para un `ofertaId`
- **WHEN** se recibe nuevamente `OfertaAceptada` (con el mismo o distinto `eventoId`)
- **THEN** no se crea otra beca y no se repite ningún evento

#### Scenario: OfertaAceptada con datos obligatorios incompletos
- **GIVEN** un evento `OfertaAceptada` al que le faltan datos obligatorios como universidad o periodo
- **WHEN** Gestión de la Beca recibe el evento
- **THEN** no crea una beca incompleta ni da el evento por procesado, y responde error para permitir corrección y reintento

### Requirement: Activación de la beca al recibir CompromisoAprobado
El sistema MUST activar una beca Otorgada al recibir `CompromisoAprobado` desde Programas con el mismo `becaId`, contando la activación como el primer periodo cubierto. Activar una beca ya Activa MUST NOT cambiar estado ni repetir `BecaActivada`. Si la beca aún no existe, el sistema MUST responder fallo transitorio sin marcar el evento procesado. (INV-BEC-14)

#### Scenario: Compromiso aprobado para beca otorgada
- **GIVEN** una beca en estado Otorgada creada desde `OfertaAceptada` con un `becaId`
- **WHEN** Gestión de la Beca recibe `CompromisoAprobado` con ese mismo `becaId`
- **THEN** la beca pasa a estado Activa
- **AND** se registra `BecaActivada` en bitácora y outbox

#### Scenario: Primer periodo cubierto al activar
- **GIVEN** una beca de 4 periodos que se activa
- **WHEN** queda Activa
- **THEN** cuenta 1 periodo cubierto y admite hasta 3 renovaciones

#### Scenario: Recepción repetida de CompromisoAprobado
- **GIVEN** una beca que ya está en estado Activa
- **WHEN** se vuelve a recibir `CompromisoAprobado` para su `becaId`
- **THEN** no cambia nada y no se registra otro evento `BecaActivada`

#### Scenario: CompromisoAprobado recibido antes que OfertaAceptada
- **GIVEN** un evento `CompromisoAprobado` cuyo `becaId` aún no existe en Gestión de la Beca
- **WHEN** el receptor recibe el evento
- **THEN** no lo marca como procesado y responde fallo transitorio para que Programas reintente hasta que exista la beca

### Requirement: Estado de la beca para los demás servicios
El sistema MUST informar a los servicios autorizados el becario y el estado vigente de una beca, con el nombre exacto del estado (`Otorgada`, `Activa`, `Renovada`, `Suspendida`, `Concluida` o `Revocada`), y MUST NOT modificar nada al consultarlo. Si la beca no existe MUST informarlo sin inventar un estado. (RN-26)

#### Scenario: Consulta de una beca activa
- **GIVEN** una beca Activa
- **WHEN** el servicio de pagos consulta su estado
- **THEN** recibe el becario y el estado `"Activa"`

#### Scenario: Beca inexistente
- **GIVEN** un identificador de beca que no existe
- **WHEN** se consulta su estado
- **THEN** el sistema informa que no existe

#### Scenario: Consulta sin autorización
- **GIVEN** un cliente que no es un servicio autorizado
- **WHEN** consulta el estado de una beca
- **THEN** el sistema le niega el acceso

### Requirement: Cambios de estado de la beca con registro y orden
Todo cambio de estado de la beca MUST registrarse en la bitácora inmutable en la misma transacción que el cambio con actor u origen, fecha y hora, y MUST publicarse por outbox con un número de versión creciente por beca para que los consumidores descarten avisos fuera de orden. Si falla la bitácora, el cambio MUST NOT confirmarse. Las becas Concluida y Revocada MUST NOT admitir ninguna transición posterior. (INV-BEC-01, INV-BEC-02, INV-BEC-12, RN-03, RN-19)

#### Scenario: Aviso con versión creciente
- **GIVEN** una beca que pasa de Otorgada a Activa
- **WHEN** se publica el cambio
- **THEN** `BecaActivada` lleva una `versionDeEstado` mayor que `BecaOtorgada` de esa beca

#### Scenario: Estado final inmodificable
- **GIVEN** una beca Concluida o Revocada
- **WHEN** cualquier operación intenta cambiar su estado
- **THEN** el sistema la rechaza y la beca no cambia

#### Scenario: Atomicidad entre cambio y bitácora
- **GIVEN** una operación que crea o activa una beca
- **WHEN** falla el guardado en la bitácora inmutable
- **THEN** la transacción se revierte y no queda persistida ni la beca ni el mensaje de outbox

### Requirement: Entrega autenticada de la activación al historial de Programas

Con el destino dedicado habilitado, el outbox de Gestión de Becas SHALL enviar `BecaActivada` a Programas con un JWT de servicio de Keycloak de rol `Integracion` y audiencia `programas-api`. SHALL conservar el `eventoId` y el `becaId` de la activación, y marcar el evento entregado tras una respuesta exitosa.

#### Scenario: Activación con o sin compromiso

- **WHEN** la beca pasa a Activa al aceptar una oferta sin compromiso o después de aprobar un compromiso obligatorio
- **THEN** Programas recibe el evento automáticamente y muestra Activa en el historial para el mismo `becaId`

#### Scenario: Fallo de autenticación o entrega

- **WHEN** Keycloak o Programas no confirma la solicitud
- **THEN** el evento conserva su estado pendiente y el despachador reintenta con el mismo `eventoId`

#### Scenario: Destino dedicado de Programas

- **WHEN** la URL de Programas también figura entre los destinos generales
- **THEN** esa URL recibe una sola entrega autenticada de `BecaActivada` por intento
