## ADDED Requirements

### Requirement: Privacidad de mi beca en el portal
El portal MUST ofrecer al Becario, en `/reporteria/privacidad`, por cada una de sus becas: los donantes de su programa, los datos que se compartirían, los que nunca se comparten, el estado actual del consentimiento y su historial; y MUST permitirle otorgarlo eligiendo solo entre los datos que la API declara compartibles (con el texto del testimonio cuando lo elige) y retirarlo en cualquier momento. Los datos que nunca se comparten MUST mostrarse solo como información, sin opción para autorizarlos. (RF-33, HU-67, CA-67.1 a CA-67.4)

#### Scenario: Becario que nunca decidió
- **GIVEN** un becario sin consentimiento registrado
- **WHEN** abre Mi privacidad
- **THEN** ve el estado «Sin decisión», los donantes de su programa y los datos que se compartirían y los que nunca se comparten

#### Scenario: Otorgar con testimonio
- **GIVEN** un becario en Mi privacidad
- **WHEN** marca Nombre, Carrera y Testimonio, escribe el testimonio y confirma
- **THEN** el portal envía esos tres datos con el texto y muestra el estado «Otorgado» con su fecha

#### Scenario: Testimonio sin texto
- **GIVEN** un becario que marcó Testimonio
- **WHEN** confirma sin escribir el texto
- **THEN** el portal no envía la solicitud e indica que falta el testimonio

#### Scenario: Retirar
- **GIVEN** un becario con consentimiento Otorgado
- **WHEN** elige Retirar consentimiento
- **THEN** el estado pasa a «Retirado» y el cambio aparece en el historial

### Requirement: Reportes de impacto en el portal
El portal MUST permitir a la Dirección, en `/reporteria/impacto`, elegir donante, programas opcionales y periodo; generar el reporte y ver su vista previa con la fecha y hora de corte, la sección agregada por programa y los perfiles individuales autorizados; descargar el PDF; exportarlo y enviarlo al contacto del donante; ver los reportes anteriores del donante; y programar o cancelar el envío automático al cierre de cada periodo. (RF-34, HU-68)

#### Scenario: Vista previa
- **GIVEN** la Dirección eligió donante y periodo
- **WHEN** genera el reporte
- **THEN** ve la vista previa con la fecha y hora de corte y los becarios por programa

#### Scenario: Periodo sin datos
- **GIVEN** un donante sin aportes ni becarios en el periodo elegido
- **WHEN** la Dirección genera el reporte
- **THEN** el portal muestra que no hay datos y conserva el donante y el periodo elegidos

#### Scenario: Donante sin correo
- **GIVEN** un reporte generado para un donante sin correo válido
- **WHEN** la Dirección elige Exportar y enviar
- **THEN** el portal muestra el aviso de actualizar el contacto y deja disponible la descarga del PDF

#### Scenario: Envío programado
- **GIVEN** un donante sin envío programado
- **WHEN** la Dirección programa el envío al cierre de cada periodo
- **THEN** la programación aparece activa y se puede cancelar
