# Spec Delta: reporte-de-impacto

## Purpose

Generar en minutos, por donante y periodo, un reporte del uso de su aporte con datos agregados y anonimizados, y enviárselo sin exponer información sensible de los becarios (RF-33; HU-68).

## ADDED Requirements

### Requirement: Contenido agregado del reporte
El sistema MUST generar, para un donante, uno o todos los programas que financia y un periodo académico, un reporte con número de becarios, distribución por universidad y carrera, aporte del donante frente a lo comprometido y desembolsado, promedio académico agregado y tasas de renovación, conclusión y revocación. (RF-33, CA-68.1)

#### Scenario: Donante con dos programas
- **GIVEN** un donante que financia 2 programas con 30 becarios en total en 2026-2
- **WHEN** la Dirección genera su reporte de impacto de 2026-2
- **THEN** el reporte muestra 30 becarios, su distribución por universidad y carrera, el promedio agregado y la ejecución de su aporte

### Requirement: Sin datos sensibles individuales
El reporte de impacto MUST NOT contener ingreso familiar, composición familiar ni identificación de ningún becario. (RN-22, CA-68.2)

#### Scenario: Revisión del reporte
- **GIVEN** cualquier reporte de impacto generado
- **WHEN** se revisa su contenido
- **THEN** no contiene ingreso familiar, composición familiar ni identificación de ningún becario

### Requirement: Protección de grupos pequeños
Si una carrera o universidad tiene menos becarios que el umbral configurado (por defecto 5), el sistema MUST agruparla en "Otras"; si "Otras" queda por debajo del umbral, MUST sumarla al grupo más pequeño restante. (HU-68 FA-1, CA-68.4)

#### Scenario: Carrera con dos becarios
- **GIVEN** un reporte donde la carrera Arquitectura tiene 2 becarios
- **WHEN** se genera el reporte
- **THEN** Arquitectura aparece dentro de "Otras" y no por separado

### Requirement: Perfiles individuales con consentimiento
El reporte MUST incluir una sección de perfiles individuales solo con los becarios cuyo consentimiento de presentación aplica a la fecha de corte, y solo con los datos que autorizaron; si ninguno aplica, MUST indicar que no hay perfiles individuales. (HU-68 paso 4, FA-2, CA-68.3)

#### Scenario: Cuatro consentimientos de treinta
- **GIVEN** 30 becarios de un donante, de los que 4 otorgaron consentimiento
- **WHEN** se genera el reporte
- **THEN** la sección individual contiene exactamente esos 4 becarios

#### Scenario: Ningún consentimiento
- **GIVEN** un donante cuyos becarios no otorgaron consentimiento
- **WHEN** se genera el reporte
- **THEN** el reporte sale solo con la sección agregada e indica que no hay perfiles individuales

### Requirement: Vista previa con fecha de corte
Antes de exportar, el sistema MUST mostrar a la Dirección la vista previa del reporte con su fecha de corte. (HU-68 paso 5)

#### Scenario: Vista previa
- **GIVEN** la Dirección eligió donante, programas y periodo
- **WHEN** el sistema termina de calcular el reporte
- **THEN** muestra la vista previa con la fecha y hora de corte de los datos

### Requirement: Exportar y enviar al donante
El sistema MUST exportar el reporte en PDF, guardarlo en el servicio de archivos de la Fundación y enviarlo al correo del contacto registrado del donante; si el donante no tiene correo válido, MUST permitir descargarlo sin enviarlo e indicar que se actualice el contacto. (HU-68 pasos 6 y 7, FA-4, CA-68.5)

#### Scenario: Envío al donante
- **GIVEN** un donante con correo de contacto registrado
- **WHEN** la Dirección elige Exportar y enviar
- **THEN** el donante recibe el PDF por correo
- **AND** la bitácora registra el envío con usuario, donante, periodo y archivo

#### Scenario: Donante sin correo
- **GIVEN** un donante sin correo válido
- **WHEN** la Dirección elige Exportar y enviar
- **THEN** el PDF se genera y queda disponible para descargar, no se envía, y el sistema indica actualizar el contacto del donante

### Requirement: Sin datos para el periodo
Si el donante no tiene aportes ni becarios en el periodo elegido, el sistema MUST NOT generar el reporte, MUST informarlo y MUST conservar los filtros. (HU-68 FA-3)

#### Scenario: Periodo sin aportes
- **GIVEN** un donante sin aportes en 2025-1
- **WHEN** la Dirección pide su reporte de 2025-1
- **THEN** el sistema informa que no hay datos y conserva los filtros elegidos

### Requirement: Generación rápida
El sistema MUST generar el reporte sin trabajo manual y en menos de 2 minutos para un donante con hasta 3 programas. (Objetivo del PRD, CA-68.6)

#### Scenario: Donante con tres programas
- **GIVEN** un donante que financia 3 programas
- **WHEN** la Dirección genera su reporte
- **THEN** la vista previa está lista en menos de 2 minutos

### Requirement: Envío periódico programado
El sistema MUST permitir a la Dirección programar el envío automático del reporte de un donante al cierre de cada periodo académico, generado en segundo plano con las mismas reglas. (HU-68 FA-5)

#### Scenario: Cierre de periodo
- **GIVEN** un envío programado para el donante D
- **WHEN** el periodo 2026-2 deja de ser el periodo actual
- **THEN** el sistema genera y envía el reporte de 2026-2 del donante D con las mismas reglas de anonimización y consentimiento

### Requirement: Acceso al reporte de impacto
Solo usuarios con el permiso de generar reportes de impacto (base: Dirección) MUST poder generar, exportar o programar reportes de impacto; el donante MUST NOT tener acceso a la plataforma. (HU-68, RD-23)

#### Scenario: Coordinador sin permiso
- **GIVEN** un Coordinador sin el permiso de generar reportes de impacto
- **WHEN** intenta generar un reporte de impacto
- **THEN** el sistema le niega el acceso
