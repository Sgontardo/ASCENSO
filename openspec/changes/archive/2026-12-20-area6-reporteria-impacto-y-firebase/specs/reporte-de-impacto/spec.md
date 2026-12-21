## ADDED Requirements

### Requirement: Normalización de promedios académicos del Área 5 con escala máxima

The system MUST project academic averages from Area 5 events (`ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`), validate `escalaMaxima > 0` and `0 <= promedio <= escalaMaxima`, normalize them to `0–20` preserving `PromedioOriginal` and `EscalaMaxima`, and reject missing/invalid scales except the explicit university-certified rule of `20`.

#### Scenario: Promedios en escalas distintas se normalizan a 0-20 con trazabilidad
- **WHEN** llegan un `ReporteAcademicoRecibido` con `promedio = 85`, `escalaMaxima = 100` y un `ReporteAcademicoTardio` con `promedio = 4.5`, `escalaMaxima = 5`
- **THEN** se guardan normalizados a `17.0000` y `18.0000` en `promedio_proyectado` conservando `PromedioOriginal` y `EscalaMaxima`, y solo se agregan en el reporte de impacto cuando cumplen el umbral configurado

#### Scenario: Evento certificado por universidad aplica escala 20 cuando viene sin escala explícita
- **WHEN** llega `ReporteAcademicoCertificadoPorUniversidad` (o un `ReporteAcademicoRecibido` reetiquetado con `origen = "Universidad"` sin `escalaMaxima` ni `reporteId`) con `promedio` válido
- **THEN** se aplica `escalaMaxima = 20` y se persiste el promedio normalizado; si `promedio` es `null`, se acepta sin modificar `promedio_proyectado`

#### Scenario: Promedio sin escala válida o fuera de rango es rechazado sin mezclarse
- **WHEN** llega un `ReporteAcademicoRecibido` de `Becario` sin `escalaMaxima`, con `escalaMaxima <= 0` o con `promedio > escalaMaxima`
- **THEN** `ProyeccionesDeImpacto` devuelve `Validacion.EventoIncompleto`, no escribe fila en `promedio_proyectado` y no bloquea a `ProyeccionesDeRiesgo`

#### Scenario: Evento académico más antiguo no sobrescribe un promedio más reciente
- **WHEN** llega un evento de promedio para la misma `(becaId, periodo)` con `ocurridoEn` anterior al `RegistradoEn` almacenado
- **THEN** se conserva la versión más reciente sin sobrescribirla

### Requirement: Diseño institucional del PDF de reporte de impacto y almacenamiento en Firebase Storage

The system MUST render impact reports as structured institutional PDFs with a vector logo, executive summary, `0–20` normalized averages, and privacy notices using uncompressed WinAnsi streams, store them via `IAlmacenDeArchivos` without a `bytea` table, fail closed with HTTP 503 on storage errors, and forbid the in-memory store outside `Development`.

#### Scenario: El PDF incluye encabezado con logotipo institucional y respeta privacidad y anonimización
- **WHEN** se genera el PDF de un reporte de impacto
- **THEN** contiene encabezado `FUNDACIÓN ASCENSO`, operadores vectoriales de logotipo, secciones estructuradas, escala `0–20`, aviso de privacidad/anonimización, numeración de páginas y no incluye grupos menores al umbral ni datos socioeconómicos

#### Scenario: El PDF se persiste en IAlmacenDeArchivos sin tabla bytea y falla cerrado con 503
- **WHEN** se guarda o descarga un PDF de impacto
- **THEN** se usa la clave `reporteria/impacto/{reporteId}.pdf` sin tabla `pdf_de_reporte_de_impacto`; un fallo de almacén devuelve HTTP `503` sin confirmar el reporte, y `AlmacenDeArchivos:UsarSimulado=true` impide arrancar fuera de `Development`
