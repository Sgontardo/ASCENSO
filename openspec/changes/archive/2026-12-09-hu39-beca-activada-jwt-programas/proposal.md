## Why

El historial de Programas (HU-39, RF-18) depende de `BecaActivada` para reflejar el estado de Gestión de Becas. Su receptor requiere autorización de integración y el publicador general de Gestión de Becas no adjunta un JWT.

## What Changes

- Entregar `BecaActivada` desde el outbox de Gestión de Becas al receptor de Programas con JWT de servicio de Keycloak.
- Configurar un destino exclusivo para ese evento y conservar los destinos generales.
- Verificar el estado del historial para el mismo `becaId` con y sin compromiso.

## Capabilities

### Modified Capabilities

- `seguimiento`

## Impact

Programas conserva Otorgamiento y su proyección del historial. El envío autenticado utiliza `GESTION_BECAS_PROGRAMAS_EVENTOS_URL`, `GESTION_BECAS_PROGRAMAS_CLIENT_ID` y `GESTION_BECAS_PROGRAMAS_CLIENT_SECRET`.
