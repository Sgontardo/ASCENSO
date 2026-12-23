## ADDED Requirements

### Requirement: Validación de entrada declarativa en Comunicaciones y Reportería
`Comunicaciones` and `Reporteria` MUST validate the shape of every command and query that carries user input with FluentValidation inside `ValidacionBehavior` (ids not empty, lengths, `csv`/`pdf` formats, `Desde <= Hasta` ranges, pagination and known enum values), before the handler runs. Each rule SHALL return the same `Validacion.*` error code and message the service already used, and business rules SHALL remain in the aggregate or the handler.

#### Scenario: Rango de fechas invertido en la bitácora
- **GIVEN** una búsqueda en la bitácora con `Desde` posterior a `Hasta`
- **WHEN** se envía la consulta
- **THEN** el servicio responde `400` con el código de rango inválido de la bitácora sin consultar la base de lectura

#### Scenario: Formato de exportación desconocido
- **GIVEN** una exportación de la bitácora o del consolidado institucional con formato `xlsx`
- **WHEN** se solicita
- **THEN** el servicio responde `400` con el código de formato inválido

#### Scenario: Consulta con asunto demasiado corto
- **GIVEN** un postulante que abre una consulta con asunto de 2 caracteres
- **WHEN** la envía
- **THEN** el servicio responde `400` con el código `Validacion.AsuntoDeConsulta`

#### Scenario: Paginación de notificaciones fuera de rango
- **GIVEN** un usuario que pide la página 0 o un tamaño mayor a 100
- **WHEN** consulta sus notificaciones
- **THEN** el servicio responde `400`

#### Scenario: Código específico conservado
- **GIVEN** un validador que declara un código `Validacion.*`
- **WHEN** la regla falla
- **THEN** la respuesta conserva ese código en lugar de `Validacion.Datos`
