## ADDED Requirements

### Requirement: Autenticación M2M obligatoria en endpoints internos de OTP
`POST /api/identidad/otp/emitir` and `POST /api/identidad/otp/validar` in `Ascenso.Administracion` MUST require `PoliticaServicioInterno` (roles `Integracion` or `ServicioInterno`, audience `administracion-api`) without requiring 2FA for service tokens. When `ADMINISTRACION_OTP_CLIENTES_PERMITIDOS` is configured, the `azp` claim MUST match one allowed client.

#### Scenario: Solicitud sin token o con audiencia inválida
- **WHEN** un cliente invoca `/api/identidad/otp/emitir` o `/api/identidad/otp/validar` sin JWT o con audiencia distinta de `administracion-api`
- **THEN** Administración responde `401 Unauthorized` sin emitir ni validar códigos OTP

#### Scenario: Rol humano o cliente azp no autorizado
- **WHEN** un token con rol humano o con `azp` fuera de `ADMINISTRACION_OTP_CLIENTES_PERMITIDOS` invoca los endpoints de OTP
- **THEN** Administración responde `403 Forbidden`

#### Scenario: Servicio autorizado emite y valida OTP
- **WHEN** una cuenta de servicio con rol `Integracion`, audiencia `administracion-api` y `azp` permitido invoca emitir y validar OTP
- **THEN** Administración ejecuta la operación conservando los contratos `200`/`400`/`422`/`429`/`503` y sin registrar el código en bitácora

### Requirement: Ampliación del catálogo M2M en Keycloak para Área 5 e integraciones interáreas
`deploy/keycloak/realm-ascenso.json` MUST define the 9 pending M2M clients (`gestion-becas-configuracion-academica`, `gestion-becas-presupuesto`, `gestion-becas-d8`, `postulaciones-administracion`, `evaluacion-administracion`, `programas-administracion`, `programas-comunicaciones`, `gestion-becas-administracion`, `desembolsos-eventos`) without any `secret` property. `aprovisionar-demo.ps1` and `docker-compose.yml` MUST wire them idempotently.

#### Scenario: Clientes M2M versionados sin secretos y aprovisionamiento idempotente
- **WHEN** se valida `deploy/keycloak/realm-ascenso.json` y se analiza `deploy/keycloak/aprovisionar-demo.ps1`
- **THEN** los 9 clientes nuevos tienen `defaultClientScopes: ["roles", "basic"]`, `clientAuthenticatorType: "client-secret"`, `fullScopeAllowed: true`, sus mappers de audiencia, sus cuentas de servicio con rol exacto y cero propiedades `secret`
