## ADDED Requirements

### Requirement: Centro de notificaciones con campana en tiempo real (HU-62)
The portal MUST show in the topbar bell the number of unread notifications of the signed-in user, update it live from the `notificacionNueva` event of `/hubs/notificaciones`, and offer `/comunicaciones/notificaciones` to list notifications page by page, mark one as read and follow its link.

#### Scenario: Llega una notificación mientras el usuario navega
- **GIVEN** un usuario con 2 notificaciones no leídas y la campana mostrando 2
- **WHEN** el hub envía `notificacionNueva`
- **THEN** la campana muestra 3 sin recargar la página

#### Scenario: Marcar como leída
- **GIVEN** el centro de notificaciones con una notificación no leída
- **WHEN** el usuario la marca como leída
- **THEN** el portal llama a `POST /api/comunicaciones/notificaciones/{id}/leida` y la muestra como leída

#### Scenario: Sin notificaciones
- **WHEN** el usuario abre el centro y no tiene notificaciones
- **THEN** ve un estado vacío que lo explica

### Requirement: Consultas del postulante o becario (HU-65)
The portal MUST let a `Postulante` or `Becario` list their consultations, open a new one about an own application or scholarship with subject, message and an optional PDF/JPG/PNG attachment, read the thread, write and close it, refreshing live from `consultaActualizada`.

#### Scenario: Abrir una consulta válida
- **GIVEN** un postulante con una postulación propia
- **WHEN** elige la postulación, escribe un asunto de al menos 3 caracteres y un mensaje y envía
- **THEN** el portal envía `POST /api/comunicaciones/consultas` en multipart con un `idCliente` y muestra la consulta en «Abierta»

#### Scenario: Asunto demasiado corto
- **WHEN** el postulante envía un asunto de 2 caracteres
- **THEN** el portal muestra el aviso en el campo y no envía la consulta

#### Scenario: Consulta cerrada
- **GIVEN** una consulta en estado `Cerrada`
- **WHEN** el solicitante abre el hilo
- **THEN** no ve el formulario para escribir y se le sugiere abrir una consulta nueva

### Requirement: Bandeja de consultas del personal (HU-66)
The portal MUST let a `Coordinador`, `Direccion` or `AdministradorFinanciero` see the consultations in their scope filtered by state, highlighted when they exceed the business-day limit, and from the thread answer, derive to the financial administrator and close them.

#### Scenario: Filtrar por estado
- **WHEN** el coordinador elige el estado «Abierta»
- **THEN** el portal pide `GET /api/comunicaciones/consultas/bandeja?estado=Abierta`

#### Scenario: Consulta sin respuesta resaltada
- **GIVEN** una consulta con `resaltada = true`
- **WHEN** se muestra la bandeja
- **THEN** la fila indica los días hábiles sin respuesta

#### Scenario: Derivar al Administrador financiero
- **WHEN** el coordinador deriva una consulta
- **THEN** el portal envía `POST /api/comunicaciones/consultas/{id}/derivacion` con `rol = AdministradorFinanciero`
