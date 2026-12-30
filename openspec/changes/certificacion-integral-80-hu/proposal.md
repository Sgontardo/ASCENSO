## Why

La demo base comparte casos mutables. Certificar una historia puede consumir la entrada de otra, y los datos precargados no prueban que se ejecuten las transiciones ni sus integraciones.

## What Changes

- Orquestar los sembrados de certificación por lote sin reemplazar los datos existentes.
- Trazar las HU‑01 a HU‑80 a los RF del catálogo oficial y documentar casos positivos, negativos y excepcionales con su evidencia esperada.
- Aislar entradas de verificación y distinguir pruebas de persistencia, pruebas de contratos y ejecución de los flujos de extremo a extremo.

## Capabilities

### Modified Capabilities

- `demo-seed-negocio`: sembrado optativo por lote, comprobación de vínculos y guía de evidencia.

## Impact

Herramientas de demo de Postulaciones, Evaluación, Programas, Gestión de Becas, Desembolsos, Comunicaciones, Reportería y Administración. Trazabilidad en los RF y reglas asociados a las 80 HU del catálogo oficial y a los RNF de seguridad y auditoría. No se agregan endpoints ni migraciones de producción.
