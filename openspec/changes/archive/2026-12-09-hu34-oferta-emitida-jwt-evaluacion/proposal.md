## Why

Evaluación retira a una postulación propuesta de la lista de espera al recibir `OfertaEmitida`. La ruta autenticada de Programas hacia Evaluación incluye los cierres de oferta, pero aún no incluye la emisión de la oferta de reemplazo.

## What Changes

- Enviar `OfertaEmitida` al receptor existente de Evaluación con el JWT de servicio de su cliente.
- Conservar la entrega a Postulaciones con su propio JWT cuando su destino está configurado.
- Verificar en Compose el paso de `Propuesta` a `Llamada` de la misma postulación al emitir la oferta.

## Capabilities

### Modified Capabilities

- `programas-y-fondos`

## Impact

Integración de HU-34 (RF-15) con la lista de espera de HU-24 (RF-10). Otorgamiento sigue en Programas.
