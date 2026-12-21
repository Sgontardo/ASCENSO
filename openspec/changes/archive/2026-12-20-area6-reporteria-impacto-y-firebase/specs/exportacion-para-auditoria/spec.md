## ADDED Requirements

### Requirement: Paquetes ZIP de auditoría en Firebase Storage sin tabla bytea y purga remota

The system MUST store, download, and purge expired external audit ZIP packages through `IAlmacenDeArchivos` using sanitized keys without the `reporteria.paquete_de_auditoria` `bytea` table, marking exports as failed if saving fails and responding HTTP 503 on storage errors or 410 when missing.

#### Scenario: Generación, descarga y purga de paquetes ZIP mediante IAlmacenDeArchivos
- **WHEN** se completa una exportación de auditoría, se descarga su paquete ZIP y posteriormente vence su enlace
- **THEN** se guarda y lee bajo `reporteria/auditoria/{exportacionId}.zip`, la migración elimina `reporteria.paquete_de_auditoria`, y `PurgarVencidos` elimina el objeto remoto vía `EliminarAsync`

#### Scenario: Fallo del almacén al guardar marca fallida la exportación y al descargar responde 503
- **WHEN** `IAlmacenDeArchivos.GuardarAsync` falla al completar un paquete o `ObtenerAsync` falla al descargar
- **THEN** la exportación nunca queda `Generada` sin archivo guardado, el fallo de lectura devuelve HTTP `503`, y un objeto ausente devuelve HTTP `410`
