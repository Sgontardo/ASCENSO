# Spec Delta

## ADDED Requirements

### Requirement: Anulación de plazos del comité al desactivar un usuario
Cuando Comunicaciones reciba el evento `UsuarioDesactivado` de Administración, MUST anular todos los plazos `RevisionDelComite` en estado `Pendiente` cuyo responsable sea el usuario desactivado, en cualquier programa o ciclo, y MUST NOT modificar los plazos de otros responsables ni plazos de otros tipos. La operación MUST ser idempotente ante entregas repetidas del mismo evento y MUST impedir recordatorios o avisos posteriores sobre los plazos anulados. (HU-64, HU-75, RD-21)

#### Scenario: Evaluador desactivado
- **GIVEN** una evaluadora con un plazo `RevisionDelComite` en estado `Pendiente`
- **WHEN** Comunicaciones recibe `UsuarioDesactivado` con su `usuarioId`
- **THEN** el plazo queda en estado `Anulado`
- **AND** se registra `PlazoAnulado` en la bitácora y el outbox de Comunicaciones
- **AND** el plazo ya no es considerado por los trabajos de avisos y recordatorios del comité

#### Scenario: Varios plazos del mismo evaluador
- **GIVEN** un evaluador con plazos `RevisionDelComite` pendientes en más de un programa o ciclo
- **WHEN** Comunicaciones recibe `UsuarioDesactivado` con su `usuarioId`
- **THEN** todos los plazos `RevisionDelComite` pendientes de ese evaluador quedan en estado `Anulado`

#### Scenario: Evento duplicado
- **GIVEN** un evento `UsuarioDesactivado` ya procesado y sus plazos en estado `Anulado`
- **WHEN** se entrega de nuevo el mismo `eventoId`
- **THEN** no se registran nuevos eventos de bitácora ni mensajes de outbox
- **AND** los plazos permanecen en estado `Anulado`

#### Scenario: No afecta a otros responsables
- **GIVEN** otro evaluador con un plazo `RevisionDelComite` en estado `Pendiente`
- **WHEN** Comunicaciones recibe `UsuarioDesactivado` de un evaluador distinto
- **THEN** el plazo del otro evaluador permanece en estado `Pendiente`
