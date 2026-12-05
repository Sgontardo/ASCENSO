## Why

Las pruebas de HU-01 validan el perfil con catálogos simulados. El cliente HTTP debe ajustarse al contrato autenticado de Programas, y el perfil debe guardar el periodo actual al registrarse y actualizarse (RF-01, HU-01 FA-5, RD-105).

## What Changes

- Consultar los convenios mediante las rutas publicadas por Programas con un token de servicio de Keycloak.
- Consultar el periodo actual de Calendario en cada guardado válido. Responder 503 si Calendario no entrega un periodo.

## Capabilities

### New Capabilities

### Modified Capabilities

- `postulaciones` incorpora el contrato de los catálogos externos usados por el perfil.

## Impact

- Postulaciones consume Programas (Área 3), Keycloak y el endpoint de periodo actual del Área 7.
- CA-01.6 y el acceso del coordinador que depende de una postulación enviada siguen vinculados a HU-05.
