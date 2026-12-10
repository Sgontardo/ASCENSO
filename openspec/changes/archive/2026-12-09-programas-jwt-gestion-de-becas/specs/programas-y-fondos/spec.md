## ADDED Requirements

### Requirement: Entrega autenticada de eventos de otorgamiento a Gestión de Becas

Con el destino dedicado habilitado, Programas MUST enviar `OfertaAceptada` y `CompromisoAprobado` desde su outbox a Gestión de Becas con el JWT de servicio obtenido de Keycloak. El sobre MUST conservar su `eventoId` y contenido. (RF-16, RF-17, HU-35 y HU-38)

#### Scenario: Entrega autenticada de cada evento

- **GIVEN** un evento de aceptación o aprobación y la integración configurada
- **WHEN** el despachador procesa el evento
- **THEN** el receptor dedicado recibe el evento con un encabezado Bearer y los demás destinos conservan sus publicaciones

#### Scenario: Destino dedicado repetido en la lista general

- **GIVEN** la URL dedicada también está en `EVENTOS_DESTINOS`
- **WHEN** el despachador entrega el evento
- **THEN** esa URL recibe solo la solicitud autenticada

#### Scenario: Fallo al obtener el token o entregar el evento

- **WHEN** Keycloak o el receptor devuelve un error
- **THEN** el mensaje queda pendiente de reintento con el mismo `eventoId`
