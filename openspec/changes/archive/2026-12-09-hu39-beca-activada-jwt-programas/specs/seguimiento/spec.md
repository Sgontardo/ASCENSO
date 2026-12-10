## ADDED Requirements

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
