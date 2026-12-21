## ADDED Requirements

### Requirement: Autorización dinámica por permisos D-A7-08 y 2FA en Programas
`Ascenso.Programas` MUST conservar `[RequiereTipoDeUsuario]` en todo request y validar permisos D-A7-08 y alcance contra `IAutorizacion` sin caché entre solicitudes para personal interno (incluido `PersonalInterno` con 2FA), respondiendo `503` (fail-closed) si `IAutorizacion` no está disponible y `403` si está inactivo o sin permiso.

#### Scenario: PersonalInterno con y sin permiso dinámico
- **GIVEN** un JWT válido con 2FA de `PersonalInterno`
- **WHEN** ejecuta una operación en Programas con el permiso requerido y luego tras revocárselo
- **THEN** la primera solicitud se permite y la siguiente se deniega con `403` sin requerir nuevo JWT

#### Scenario: Fail-closed ante indisponibilidad de autorización
- **GIVEN** que `IAutorizacion` no está disponible o falla
- **WHEN** un usuario interno autenticado ejecuta una operación protegida en Programas
- **THEN** la API responde `503 Service Unavailable` sin ejecutar el handler
