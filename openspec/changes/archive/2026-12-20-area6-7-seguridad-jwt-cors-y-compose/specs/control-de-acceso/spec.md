# Spec Delta

## ADDED Requirements

### Requirement: Validación de emisor JWT interno y público en el Área 6
Cuando se configure un emisor público (`COMUNICACIONES_KEYCLOAK_ISSUER`, `REPORTERIA_KEYCLOAK_ISSUER` o `KEYCLOAK_ISSUER`), `Ascenso.Comunicaciones` y `Ascenso.Reporteria` MUST aceptar únicamente el emisor interno de `Authority` y ese emisor público exacto mediante `ValidIssuers`, manteniendo la validación de firma JWKS, audiencia y vencimiento. Sin emisor público configurado, MUST aceptar solo el emisor interno. (RF-37, RNF seguridad)

#### Scenario: Emisor público configurado por variable propia
- **GIVEN** `COMUNICACIONES_KEYCLOAK_ISSUER` o `REPORTERIA_KEYCLOAK_ISSUER` definido con barra final
- **WHEN** se construyen las opciones `JwtBearerOptions` del servicio correspondiente
- **THEN** `TokenValidationParameters.ValidIssuers` contiene exactamente el emisor interno y el emisor público normalizado sin barra final

#### Scenario: Respaldo con variable común KEYCLOAK_ISSUER
- **GIVEN** solo la variable `KEYCLOAK_ISSUER` definida en la configuración
- **WHEN** se construyen las opciones `JwtBearerOptions`
- **THEN** `ValidIssuers` contiene el emisor interno y el público, deduplicados si ambos coinciden

#### Scenario: Sin emisor público configurado
- **GIVEN** no se definió ninguna variable de emisor público
- **WHEN** se construyen las opciones `JwtBearerOptions`
- **THEN** `Authority` apunta al emisor interno y `ValidIssuers` permanece nulo
