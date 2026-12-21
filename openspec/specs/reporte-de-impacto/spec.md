# reporte-de-impacto Specification

## Purpose

Generar y enviar a cada donante el reporte de impacto de los programas que financia, sin datos sensibles y respetando los consentimientos (Área 6, HU-68).

## Requirements

### Requirement: Contenido agregado del reporte
El sistema MUST generar, para un donante, uno o todos los programas que financia y un periodo académico, un reporte con número de becarios, distribución por universidad y carrera, aporte del donante frente a lo comprometido y desembolsado, promedio académico agregado y tasas de renovación, conclusión y revocación. Cada reporte generado MUST registrarse como ReporteDeImpactoGenerado. (RF-33, HU-68 pasos 1 y 2, CA-68.1)

#### Scenario: CA-68.1 Donante con dos programas
- **GIVEN** un donante que financia 2 programas con 30 becarios en total en 2026-2
- **WHEN** la Dirección genera su reporte de impacto de 2026-2
- **THEN** el reporte muestra 30 becarios, su distribución por universidad y carrera, el promedio agregado y la ejecución de su aporte
- **AND** se registra ReporteDeImpactoGenerado

#### Scenario: Un solo programa
- **GIVEN** un donante que financia los programas A y B
- **WHEN** la Dirección genera el reporte solo del programa A
- **THEN** el reporte contiene únicamente los datos del programa A

### Requirement: Sin datos sensibles individuales
El reporte de impacto MUST NOT contener ingreso familiar, composición familiar ni identificación de ningún becario. (RN-22, HU-68 paso 3, CA-68.2)

#### Scenario: CA-68.2 Revisión del reporte
- **GIVEN** cualquier reporte de impacto generado
- **WHEN** se revisa su contenido
- **THEN** no contiene ingreso familiar, composición familiar ni identificación de ningún becario

### Requirement: Protección de grupos pequeños
Si una carrera o universidad tiene menos becarios que el umbral configurado (por defecto 5), el sistema MUST agruparla en "Otras" para que nadie pueda identificarse por descarte. (HU-68 FA-1, CA-68.4)

#### Scenario: CA-68.4 Carrera con dos becarios
- **GIVEN** un reporte donde la carrera Arquitectura tiene 2 becarios
- **WHEN** se genera el reporte
- **THEN** Arquitectura aparece dentro de "Otras" y no por separado

#### Scenario: Umbral configurado
- **GIVEN** un umbral configurado en 3 y una universidad con 4 becarios
- **WHEN** se genera el reporte
- **THEN** esa universidad aparece por separado

### Requirement: Perfiles individuales con consentimiento
El reporte MUST incluir una sección de perfiles individuales solo con los becarios cuyo consentimiento de presentación aplica a la fecha de corte, y solo con los datos que autorizaron. Si ninguno aplica, MUST indicar que no hay perfiles individuales. (HU-68 paso 4, FA-2, CA-68.3)

#### Scenario: CA-68.3 Cuatro consentimientos de treinta
- **GIVEN** 30 becarios de un donante, de los que 4 otorgaron consentimiento
- **WHEN** se genera el reporte
- **THEN** la sección individual contiene exactamente esos 4 becarios, cada uno solo con los datos que autorizó

#### Scenario: FA-2 Ningún consentimiento
- **GIVEN** un donante cuyos becarios no otorgaron consentimiento
- **WHEN** se genera el reporte
- **THEN** el reporte sale solo con la sección agregada e indica que no hay perfiles individuales

### Requirement: Vista previa con fecha de corte
Antes de exportar, el sistema MUST mostrar a la Dirección la vista previa del reporte con la fecha y hora de corte de los datos. (HU-68 paso 5)

#### Scenario: Vista previa
- **GIVEN** la Dirección eligió donante, programas y periodo
- **WHEN** el sistema termina de calcular el reporte
- **THEN** muestra la vista previa con la fecha y hora de corte de los datos

### Requirement: Exportar y enviar al donante
El sistema MUST exportar el reporte en PDF, guardarlo en el servicio de archivos de la Fundación, enviarlo al correo del contacto registrado del donante y registrar ReporteDeImpactoEnviado con usuario, donante, periodo y archivo. Si el donante no tiene correo válido, MUST permitir descargarlo sin enviarlo e indicar que se actualice el contacto. (HU-68 pasos 6 y 7, FA-4, CA-68.5)

#### Scenario: CA-68.5 Envío al donante
- **GIVEN** un donante con correo de contacto registrado
- **WHEN** la Dirección elige Exportar y enviar
- **THEN** el donante recibe el PDF por correo
- **AND** se registra ReporteDeImpactoEnviado con usuario, donante, periodo y archivo

#### Scenario: FA-4 Donante sin correo
- **GIVEN** un donante sin correo válido
- **WHEN** la Dirección elige Exportar y enviar
- **THEN** el PDF se genera y queda disponible para descargar
- **AND** no se envía y el sistema indica actualizar el contacto del donante

### Requirement: Sin datos para el periodo
Si el donante no tiene aportes ni becarios en el periodo elegido, el sistema MUST NOT generar el reporte, MUST informarlo y MUST conservar los filtros. (HU-68 FA-3)

#### Scenario: FA-3 Periodo sin aportes
- **GIVEN** un donante sin aportes ni becarios en 2025-1
- **WHEN** la Dirección pide su reporte de 2025-1
- **THEN** el sistema informa que no hay datos y conserva los filtros elegidos

### Requirement: Generación rápida
El sistema MUST generar el reporte sin trabajo manual y en menos de 2 minutos para un donante con hasta 3 programas, sin afectar las operaciones diarias. (Objetivo del PRD, RN-23, CA-68.6)

#### Scenario: CA-68.6 Donante con tres programas
- **GIVEN** un donante que financia 3 programas
- **WHEN** la Dirección genera su reporte
- **THEN** la vista previa está lista en menos de 2 minutos

### Requirement: Envío periódico programado
El sistema MUST permitir a la Dirección programar el envío automático del reporte de un donante al cierre de cada periodo académico, generado en segundo plano con las mismas reglas. (HU-68 FA-5)

#### Scenario: FA-5 Cierre de periodo
- **GIVEN** un envío programado para el donante D
- **WHEN** el periodo 2026-2 deja de ser el periodo actual
- **THEN** el sistema genera y envía el reporte de 2026-2 del donante D con las mismas reglas de anonimización y consentimiento

### Requirement: Acceso al reporte de impacto
Solo usuarios con el permiso de generar reportes de impacto (por defecto, la Dirección con verificación en dos pasos) MUST poder generar, exportar o programar reportes de impacto; el donante MUST NOT tener acceso a la plataforma. (RN-12, RD-23)

#### Scenario: Coordinador sin permiso
- **GIVEN** un Coordinador sin el permiso de generar reportes de impacto
- **WHEN** intenta generar un reporte de impacto
- **THEN** el sistema le niega el acceso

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
