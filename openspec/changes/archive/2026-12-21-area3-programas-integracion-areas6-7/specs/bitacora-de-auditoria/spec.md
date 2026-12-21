## ADDED Requirements

### Requirement: Emisión de RegistroDeBitacora desde Programas hacia Reportería
Al despachar eventos hacia un destino cuyo host contiene `reporteria` o hacia `PROGRAMAS_BITACORA_DESTINO_URL`, `Ascenso.Programas` MUST emitir además un sobre común `RegistroDeBitacora` con `eventoId` determinista derivado del mensaje de outbox, sin duplicar filas en `programas.outbox` y eliminando campos sensibles RD-25.

#### Scenario: Consolidación hacia Reportería sin afectar otros destinos
- **GIVEN** un mensaje en `programas.outbox` despachado hacia `http://reporteria:8080/internos/eventos` y `http://comunicaciones:8080/internos/eventos`
- **WHEN** el publicador HTTP envía el evento
- **THEN** solo Reportería recibe adicionalmente `RegistroDeBitacora` con `eventoId` determinista y sin datos sensibles
- **AND** `programas.outbox` conserva una sola fila por evento
