## ADDED Requirements

### Requirement: Consulta interna de uso de periodo en Gestión de Becas
`Ascenso.GestionDeBecas` MUST exponer `GET /internos/periodos/{codigo}/en-uso` protegido con rol `Integracion` o `ServicioInterno`. Debe validar el formato `AAAA-N` y reportar `enUso: true` si existe una beca (en cualquier estado, incluidas Concluida y Revocada), una renovación, un seguimiento académico, un reporte académico o una ventana de renovación ligada al periodo. (CA-78.6)

#### Scenario: Periodo en uso, libre o inválido
- **GIVEN** un periodo con formato `AAAA-N`
- **WHEN** Administración consulta `GET /internos/periodos/{codigo}/en-uso` con JWT válido
- **THEN** responde `200` con `{ codigo, enUso, motivo }` (`enUso: true` con motivo si hay datos ligados), `400` para formato inválido y `503` si falla la lectura

### Requirement: Entrega de ReporteAcademicoTardio a Reportería
`Ascenso.GestionDeBecas` MUST entregar `ReporteAcademicoTardio` también a Reportería (con `promedio` y `escalaMaxima`), no solo a Comunicaciones, de modo que Reportería reciba la entrega tardía aunque Comunicaciones no esté configurada. (§2.3.1)

#### Scenario: Entrega tardía a Reportería con o sin Comunicaciones
- **GIVEN** un mensaje `ReporteAcademicoTardio` en `outbox_mensajes`
- **WHEN** el despachador lo procesa con Reportería configurada (y opcionalmente sin Comunicaciones)
- **THEN** lo entrega a Reportería conservando `promedio` y `escalaMaxima`, y a Comunicaciones sin `promedio`

### Requirement: escalaMaxima explícita en la proyección universitaria certificada
Al publicar `ProyeccionAcademicaCertificada` (que Reportería recibe re-etiquetado como `ReporteAcademicoRecibido`), `Ascenso.GestionDeBecas` MUST incluir `escalaMaxima: 20` explícito, coherente con la normalización a 0–20 del certificado. (§2.6.3)

#### Scenario: Proyección certificada con escala 0–20
- **GIVEN** un `ReporteAcademicoCertificadoPorUniversidad` sin condiciones pendientes
- **WHEN** Gestión de Becas encola la proyección académica
- **THEN** el mensaje `ProyeccionAcademicaCertificada` incluye `escalaMaxima: 20` y Reportería lo recibe como `ReporteAcademicoRecibido`
