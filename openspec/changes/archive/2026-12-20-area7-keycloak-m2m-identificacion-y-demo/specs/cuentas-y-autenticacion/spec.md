# Spec Delta

## ADDED Requirements

### Requirement: Propagación del atributo identificacion a Keycloak
Al recibir `PerfilDePostulanteRegistrado` o `PerfilDePostulanteActualizado` (en sobre común `tipo`/`contenido` o sobre legado `nombre`/`datos`) con `cuentaId` e `identificacion` válidos, `Ascenso.Administracion` MUST establecer el atributo `identificacion` en la cuenta de Keycloak de forma idempotente preservando `becarioId` y demás atributos, y MUST NOT registrar `identificacion` en eventos ni bitácora. (HU-73, HU-40, RD-25)

#### Scenario: Evento en sobre común propaga identificacion
- **GIVEN** una cuenta en Keycloak con el atributo `becarioId`
- **WHEN** llega `PerfilDePostulanteActualizado` con `cuentaId` e `identificacion: "V-12345678"`
- **THEN** Keycloak guarda `identificacion = "V-12345678"` preservando `becarioId`
- **AND** el reenvío con el mismo `eventoId` es idempotente y no vuelve a escribir

#### Scenario: Evento en sobre legado de Postulaciones con PascalCase
- **GIVEN** un evento `PerfilDePostulanteRegistrado` recibido con `nombre` y `datos` en PascalCase (`CuentaId`, `Identificacion`)
- **WHEN** `EventosInternosController` lo recibe y se procesa la bandeja
- **THEN** se propaga `identificacion` a Keycloak sin error

#### Scenario: Evento sin identificacion no bloquea la bandeja
- **GIVEN** un evento histórico de perfil sin el campo `identificacion`
- **WHEN** se procesa en la bandeja de `Administracion`
- **THEN** finaliza sin error y no invoca a Keycloak

#### Scenario: Falla de Keycloak reintenta sin descartar
- **GIVEN** Keycloak devuelve error de integración al establecer el atributo
- **WHEN** se procesa el evento de perfil
- **THEN** el manejador devuelve fallo de integración para que la bandeja reintente
