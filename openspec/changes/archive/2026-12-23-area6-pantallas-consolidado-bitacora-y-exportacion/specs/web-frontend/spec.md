## ADDED Requirements

### Requirement: Consolidado institucional en el portal
El portal MUST ofrecer a la Dirección, en `/reporteria/consolidado`, los totales institucionales filtrados por periodo y programa y agrupados según elija, con el aviso del servidor cuando no hay datos, y MUST permitir exportarlos en CSV o PDF. (RF-35, HU-69)

#### Scenario: Consulta agrupada
- **GIVEN** la Dirección en el consolidado
- **WHEN** elige el periodo 2026-2 y agrupa por programa
- **THEN** ve los totales y una fila por programa

#### Scenario: Sin datos
- **GIVEN** filtros sin datos
- **WHEN** la Dirección consulta
- **THEN** ve el aviso de que no hay datos y los filtros se conservan

#### Scenario: Exportación en segundo plano
- **GIVEN** la Dirección con todos los periodos y programas
- **WHEN** exporta en PDF
- **THEN** el portal indica que el archivo se prepara y avisará al terminar

### Requirement: Consulta de la bitácora en el portal
El portal MUST ofrecer a la Dirección y a la Coordinación, en `/reporteria/bitacora`, la búsqueda por entidad, persona, actor, acción, programa y rango de fechas con resultados paginados, el detalle de cada registro y su exportación en CSV o PDF; MUST NOT ofrecer ninguna acción para editar o borrar registros. (RF-36, HU-71)

#### Scenario: Búsqueda por acción
- **GIVEN** la Dirección en la bitácora
- **WHEN** busca la acción PostulacionEnviada entre dos fechas
- **THEN** ve los registros que coinciden con quién, cuándo y la entidad

#### Scenario: Detalle de un registro
- **GIVEN** un resultado de la búsqueda
- **WHEN** la Dirección lo abre
- **THEN** ve el estado anterior, el nuevo, la justificación y los datos del registro, sin opciones para modificarlo

### Requirement: Exportación para auditoría en el portal
El portal MUST ofrecer a la Administración financiera y a la Dirección, en `/reporteria/auditoria`, la vista previa del paquete por programa y periodo o rango, su confirmación, la lista de sus exportaciones con estado y faltantes, la descarga del paquete mientras el enlace esté vigente y la regeneración cuando venció. (RF-37, HU-72)

#### Scenario: Vista previa y confirmación
- **GIVEN** el Administrador financiero eligió programa y periodo
- **WHEN** pide la vista previa y confirma
- **THEN** ve cuántos desembolsos, aportes y documentos incluirá y la exportación aparece en su lista

#### Scenario: Enlace vencido
- **GIVEN** una exportación cuyo enlace venció
- **WHEN** el usuario la ve en su lista
- **THEN** el portal ofrece regenerarla en lugar de descargarla
