## Why

Gestión de Becas necesita verificar la identidad de Programas al recibir los eventos que originan y activan una beca. El publicador general de Programas no agrega credenciales a esos envíos.

## What Changes

- Entregar `OfertaAceptada` y `CompromisoAprobado` a Gestión de Becas desde el outbox con un JWT de servicio emitido por Keycloak.
- Configurar un destino y un cliente confidencial exclusivos de esta integración. Conservar las suscripciones de los demás destinos.

## Capabilities

### Modified Capabilities

- `programas-y-fondos`

## Impact

Programas conserva Otorgamiento. El cambio cubre la integración de RF-16 y RF-17 (HU-35 y HU-38) con la primera etapa de Gestión de Becas y mantiene la trazabilidad del outbox. La protección del receptor, sus campos de período e identidad y la incorporación de `universidadId` pertenecen a los cambios respectivos.
