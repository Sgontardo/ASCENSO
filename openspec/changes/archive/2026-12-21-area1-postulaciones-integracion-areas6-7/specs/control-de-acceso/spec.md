## ADDED Requirements

### Requirement: ValidIssuers interno y público, autorización dinámica y proyección CA-77.3 en Postulaciones

The system MUST validate both internal and public JWT issuers via `ValidIssuers` with default audience `postulaciones-api`, authorize internal personnel dynamically against Area 7 (`IAutorizacion`, fail-closed 503), and omit socioeconomic fields from `GET /postulantes/{id}` unless `VerDatosSocioeconomicos` and program scope apply (CA-77.3).

#### Scenario: ValidIssuers acepta emisor interno y público con audiencia postulaciones-api
- **WHEN** llega una petición con JWT firmado para `KEYCLOAK_AUTHORITY` o `POSTULACIONES_KEYCLOAK_ISSUER` y audiencia `postulaciones-api`
- **THEN** la autenticación acepta ambos emisores y rechaza con `401` cualquier emisor tercero

#### Scenario: GET /postulantes/{id} omite datos socioeconómicos sin permiso VerDatosSocioeconomicos o fuera de alcance (CA-77.3)
- **WHEN** personal con 2FA consulta `GET /postulantes/{id}` sin permiso `VerDatosSocioeconomicos` (p. ej. `AdministradorFinanciero`, `Direccion` o tipo personalizado) o fuera de su alcance de programa
- **THEN** responde `200` con `ingresoFamiliar = null` e `integrantes = null`; solo incluye valores reales cuando el usuario posee `VerDatosSocioeconomicos` y alcance sobre una postulación enviada

#### Scenario: Usuario desactivado o servicio de autorización indisponible falla cerrado con 403 o 503
- **WHEN** `IAutorizacion` indica usuario inactivo/sin permiso o el servicio del Área 7 no responde
- **THEN** la operación responde `403` si está inactivo o sin permiso, y `503` si Área 7 está indisponible
