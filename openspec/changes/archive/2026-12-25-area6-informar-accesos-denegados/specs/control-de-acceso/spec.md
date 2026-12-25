## ADDED Requirements

### Requirement: Los servicios que deciden en su lado informan las denegaciones
Reportería y Comunicaciones MUST informar al servicio de autorización del Área 7 cada acceso que nieguen, con usuario, operación y motivo, para que quede registrado como AccesoDenegado en la bitácora. Si informar falla, la respuesta al usuario MUST seguir siendo el acceso denegado original. (HU-77 FA-2, FA-3, CA-77.4)

#### Scenario: Denegación por falta de permiso en Reportería
- **GIVEN** un Administrador financiero autenticado con dos pasos
- **WHEN** consulta la bitácora
- **THEN** recibe 403 con el mensaje uniforme
- **AND** la bitácora registra AccesoDenegado con el motivo SinPermiso y el servicio Reporteria

#### Scenario: El Área 7 no responde
- **GIVEN** que el servicio de autorización no contesta
- **WHEN** Comunicaciones niega una operación
- **THEN** el usuario recibe igualmente 403 y el fallo queda en el log técnico
