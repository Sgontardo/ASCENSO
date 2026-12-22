## ADDED Requirements

### Requirement: Clientes M2M de eventos en Keycloak y despliegue Compose sin secretos
`deploy/keycloak/realm-ascenso.json` MUST define the 7 event M2M clients (`postulaciones-eventos`, `evaluacion-eventos`, `programas-eventos`, `gestion-becas-eventos`, `comunicaciones-eventos`, `reporteria-eventos`, `administracion-eventos`) with role `Integracion`, required audiences, and no `secret` property. `aprovisionar-demo.ps1`, `docker-compose.yml`, and `.env.example` MUST wire them without storing secrets.

#### Scenario: Los siete clientes de eventos cumplen el contrato M2M sin secretos
- **WHEN** se valida `deploy/keycloak/realm-ascenso.json`, `deploy/keycloak/aprovisionar-demo.ps1`, `docker-compose.yml` y `.env.example`
- **THEN** los 7 clientes tienen `defaultClientScopes: ["roles", "basic"]`, `clientAuthenticatorType: "client-secret"`, `fullScopeAllowed: true`, sus mappers de audiencia exactos, sus cuentas `service-account-*` con rol `Integracion`, cero propiedades `secret` y variables vacías en `.env.example`
