# Spec Delta

## ADDED Requirements

### Requirement: Aceptación del emisor público de Keycloak en despliegue contenedorizado

Cuando se configure el emisor público de Keycloak, Programas MUST aceptar tokens cuyo `iss` sea ese
emisor además del emisor interno del realm, manteniendo la validación de firma, audiencia y
vencimiento, y MUST rechazar cualquier otro emisor. (RF-37)

#### Scenario: Token del navegador con emisor público

- **GIVEN** Programas en Compose con `PROGRAMAS_KEYCLOAK_ISSUER=http://localhost:8080/realms/ascenso`
- **WHEN** el portal envía un token de un usuario emitido por ese emisor público
- **THEN** Programas valida el token y responde según el rol y los claims del usuario

#### Scenario: Token de servicio con emisor interno

- **GIVEN** el mismo Programas con el emisor público configurado
- **WHEN** Evaluación o Gestión de Becas envía un token `client_credentials` emitido con el emisor
  interno del realm
- **THEN** Programas acepta el token autenticado para la consulta o el evento de integración

#### Scenario: Token de otro emisor

- **WHEN** llega un token firmado por un emisor distinto al público y al interno configurados
- **THEN** Programas responde `401` y no procesa la operación

#### Scenario: Sin emisor público configurado

- **GIVEN** Programas sin `PROGRAMAS_KEYCLOAK_ISSUER`
- **WHEN** se valida un token
- **THEN** solo se acepta el emisor interno del realm, como antes del cambio
