# Spec Delta

## ADDED Requirements

### Requirement: Segundo factor y permisos en todos los servicios
Todo microservicio con operaciones del personal MUST rechazar una sesión del personal sin segundo factor y MUST decidir cada operación por el permiso y el alcance que entrega el servicio de autorización, no por el nombre del rol.

#### Scenario: Confirmar un desembolso sin segundo factor
- **GIVEN** un Administrador financiero cuya sesión no completó el segundo factor
- **WHEN** llama directamente a la operación de confirmar un desembolso
- **THEN** el servidor la rechaza y le pide completar la verificación

#### Scenario: Permiso quitado a un tipo de usuario
- **GIVEN** la Dirección quita a un tipo de usuario el permiso de revocar becas
- **WHEN** un usuario de ese tipo intenta revocar una beca en Gestión de Becas
- **THEN** el servidor la rechaza desde la siguiente operación
