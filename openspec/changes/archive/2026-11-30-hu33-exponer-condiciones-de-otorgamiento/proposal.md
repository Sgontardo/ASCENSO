## Why

Evaluación necesita un contrato HTTP de Programas para calcular la línea de corte de la HU-20 con el presupuesto y el cupo que quedan disponibles tras las reservas de la HU-33.

## What Changes

- Exponer la consulta por ciclo con monto estimado por postulación.
- Obtener los datos académicos desde Postulaciones y aplicar la misma fórmula de cobertura que en la emisión de ofertas.
- Proteger la consulta con la política JWT de integración.

## Capabilities

### Modified Capabilities

- `programas-y-fondos`: condiciones de otorgamiento para el ranking (D-A3-07, HU-33 y HU-20).

## Impact

Programas usa las URL del catálogo de ciclos y postulaciones y un cliente confidencial de Keycloak. Evaluación necesita enviar un JWT de servicio con rol `Integracion` y audiencia de Programas. Postulaciones debe publicar el catálogo en evaluación con los identificadores académicos. Los cambios de esos servicios quedan en sus áreas.
