## Context

El agregado Universidad Aliada rechaza corregir costos usados. Aplicación verifica el uso mediante `IUsoDeCostosDeMatricula`. El modelo de oferta conserva universidad, carrera, periodo y tipo de cobertura.

## Decisions

- Consultar las ofertas persistidas de cobertura total o parcial junto con las constancias de `usos_de_costos`. La propia oferta acredita el cálculo de matrícula, también para ofertas anteriores al cambio.
- La emisión que calcula con matrícula y la corrección toman como primer acceso a la universidad un bloqueo de su fila en PostgreSQL y lo mantienen hasta el fin de su transacción. La corrección vuelve a comprobar el uso bajo ese bloqueo.
- Preservar la bitácora existente de emisión y corrección. El cálculo de monto fijo es independiente de la matrícula.
