## Context

El agregado Programa de Beca administra las reservas y el agregado Oferta de Beca valida la aceptación. La oferta conserva el identificador de su reserva y el de la beca que nace al aceptarla.

## Decisions

- Usar el bloqueo existente del programa para reasignar la misma reserva, con su identificador, monto, cupo y operación originales.
- Proyectar las cifras por el evento existente `OfertaAceptada` en la misma transacción. La bitácora y el outbox mantienen el evento con el identificador de la beca.
- Corregir las reservas históricas mediante una migración de datos que vincule las ofertas aceptadas con su beca y recalcule el desglose.
