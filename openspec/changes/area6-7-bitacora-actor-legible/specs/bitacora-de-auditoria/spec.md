## ADDED Requirements

### Requirement: Actor legible en la bitácora
El registro de bitácora MUST identificar como actor a la persona que hizo la acción, con su rol y su nombre cuando se conoce, aunque la acción la haya traído un proceso o la informe otro servicio (un inicio de sesión con dos pasos que llega de Keycloak, un acceso denegado informado por Reportería). Solo cuando la acción la decide un proceso programado el actor MUST ser "Sistema". La pantalla de bitácora MUST mostrar los registros que corresponden al usuario al abrirse. (HU-70 paso 2, HU-71 pasos 1 a 4, HU-74, HU-77)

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
