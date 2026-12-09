## Why

Gestión de la Beca necesita identificar la universidad al crear una beca por aceptación de oferta. Hoy `OfertaAceptada` trae `becaId`, pero la universidad solo se publica en `OfertaEmitida`. Incluirla en la aceptación permite procesar las nuevas becas aunque esos eventos lleguen fuera de orden.

Trazabilidad de la primera etapa de integración de RF-16, HU-35, CA-35.1 y CA-35.2 con HU-51.

## What Changes

- Publicar `universidadId` en `OfertaAceptada` desde la oferta persistida, tanto si exige compromiso como si queda exenta.
- Conservar el `becaId` que identifica la beca en `OfertaAceptada` y `CompromisoAprobado`.
- Durante esta etapa, Programas ejecuta el otorgamiento y Gestión de la Beca consume sus eventos.

## Capabilities

### Modified Capabilities

- `programas-y-fondos`

## Impact

Programas incorpora un campo al evento de integración. Gestión de la Beca puede usarlo al crear su beca. La aceptación conserva su ruta y autorización del postulante titular. La implementación del receptor, la resolución del código de período y el traslado de Otorgamiento corresponden a cambios posteriores.
