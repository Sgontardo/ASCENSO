# Spec Delta

## ADDED Requirements

### Requirement: Aceptación del emisor público de Keycloak en despliegue contenedorizado

Cuando se configure el emisor público de Keycloak, Evaluación MUST aceptar tokens cuyo `iss` sea ese
emisor además del emisor interno del realm, manteniendo la validación de firma, audiencia y
vencimiento, y MUST rechazar cualquier otro emisor. (RF-37)

#### Scenario: Token del navegador con emisor público

- **GIVEN** Evaluación en Compose con `EVALUACION_KEYCLOAK_ISSUER=http://localhost:8080/realms/ascenso`
- **WHEN** el portal envía un token del Coordinador emitido por ese emisor público
- **THEN** Evaluación valida el token y responde según el rol y los claims del usuario

#### Scenario: Token de servicio con emisor interno

- **GIVEN** el mismo Evaluación con el emisor público configurado
- **WHEN** Programas envía un token `client_credentials` emitido con el emisor interno del realm
- **THEN** Evaluación acepta el token autenticado para el evento o la consulta de integración

#### Scenario: Token de otro emisor

- **WHEN** llega un token firmado por un emisor distinto al público y al interno configurados
- **THEN** Evaluación responde `401` y no procesa la operación

#### Scenario: Sin emisor público configurado

- **GIVEN** Evaluación sin `EVALUACION_KEYCLOAK_ISSUER`
- **WHEN** se valida un token
- **THEN** solo se acepta el emisor interno del realm, como antes del cambio
