## ADDED Requirements

### Requirement: Exportaciones institucionales en Firebase Storage sin tabla bytea

The system MUST store and retrieve institutional CSV/PDF export files through `IAlmacenDeArchivos` using sanitized keys without the `reporteria.archivo_de_reporte_institucional` `bytea` table, failing closed with HTTP 503 on synchronous errors and marking background exports as failed if saving fails.

#### Scenario: Exportación CSV y PDF guardada y descargada vía IAlmacenDeArchivos
- **WHEN** se genera y descarga una exportación institucional en CSV o PDF
- **THEN** se persiste y recupera bajo la clave `reporteria/institucional/{exportacionId}` y la migración elimina la tabla `reporteria.archivo_de_reporte_institucional`

#### Scenario: Fallo del almacén devuelve 503 en exportación síncrona o marca fallida la exportación en segundo plano
- **WHEN** `IAlmacenDeArchivos.GuardarAsync` falla al armar una exportación o `LeerAsync` falla al descargar
- **THEN** no se marca la exportación como `Lista`, el flujo síncrono responde HTTP `503` (el trabajo en segundo plano la marca fallida), y si el archivo no existe al descargar responde `404`
