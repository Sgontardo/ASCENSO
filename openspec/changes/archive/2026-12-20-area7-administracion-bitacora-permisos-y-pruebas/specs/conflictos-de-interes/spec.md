# Spec Delta

## ADDED Requirements

### Requirement: Autorización dinámica por permiso en conflictos de interés
Las operaciones protegidas de conflictos de interés en `Ascenso.Administracion` MUST exigir sesión del personal con segundo factor y decidir el acceso por los permisos vigentes del tipo de usuario (`DeclararConflictoDeInteres` para declarar o consultar los propios; `GestionarUsuarios` para listar o asignar reasignaciones), incluyendo tipos personalizados `PersonalInterno` y aplicando cambios desde la siguiente operación. (RF-37, RF-39, HU-76, HU-77, HU-79)

#### Scenario: Tipo personalizado con permiso DeclararConflictoDeInteres puede declarar
- **GIVEN** un usuario interno activo de un tipo personalizado con rol `PersonalInterno`, permiso `DeclararConflictoDeInteres` y sesión con 2FA
- **WHEN** declara un conflicto de interés válido
- **THEN** el servidor acepta la declaración y crea la reasignación pendiente

#### Scenario: Personal sin permiso recibe 403 y se registra AccesoDenegado
- **GIVEN** un Coordinador cuyo tipo perdió `DeclararConflictoDeInteres`, o un usuario sin `GestionarUsuarios` intentando listar o asignar reasignaciones
- **WHEN** invoca la operación
- **THEN** el servidor responde `403` con el mensaje uniforme y registra `AccesoDenegado`
