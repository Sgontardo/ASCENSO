# Spec Delta

## ADDED Requirements

### Requirement: Catálogo M2M completo de Áreas 4, 6 y 7 y cuentas demo
`deploy/keycloak/realm-ascenso.json` MUST corregir `gestion-becas-desembolsos` (`roles`, `basic`, `client-secret`, `fullScopeAllowed`) e incluir los clientes M2M de Áreas 4, 6 y 7 sin secretos; `aprovisionar-demo.ps1` MUST aprovisionarlos junto a los mappers `becarioId`/`identificacion` y los usuarios demo `finanzas.demo`, `direccion.demo` y `becario.demo`. (RF-37, HU-40, HU-41)

#### Scenario: Realm versionado sin secretos y con clientes M2M válidos
- **GIVEN** `deploy/keycloak/realm-ascenso.json`
- **WHEN** se valida la estructura del JSON
- **THEN** todos los clientes M2M del catálogo §5.2 tienen `serviceAccountsEnabled: true`, `clientAuthenticatorType: "client-secret"`, `fullScopeAllowed: true`, `defaultClientScopes: ["roles", "basic"]`, sus mappers de audiencia y sus `service-account-*` con los roles exactos
- **AND** ningún cliente contiene la propiedad `secret`

#### Scenario: Contexto de autorización devuelve alcance global Todos
- **GIVEN** un usuario interno con `TipoDeAlcance.Todos` o personal base sin alta con `Autorizacion:PermitirPersonalSinAlta=true`
- **WHEN** se consulta `GET /internos/autorizacion/contexto/{usuarioId}`
- **THEN** la respuesta devuelve `"alcance": "Todos"`
