# Spec Delta: recordatorios

## Purpose

Recordar a postulantes, becarios y miembros del comité sus plazos próximos con la antelación configurada por cada programa, antes de que venzan y solo si la tarea sigue pendiente (RF-30, RF-31; HU-63, HU-64).

## ADDED Requirements

### Requirement: Plazos cubiertos por recordatorios
El sistema MUST recordar estos plazos: cierre del ciclo con postulación en preparación, fecha límite de subsanación, respuesta a la oferta, entrega del compromiso, entrega del reporte académico, cierre de la ventana de renovación y cierre del periodo de revisión del comité. (HU-63, HU-64)

#### Scenario: Plazo de respuesta a una oferta
- **GIVEN** una oferta de beca emitida con fecha límite 2026-12-10
- **WHEN** el sistema registra la oferta
- **THEN** existe un plazo pendiente de respuesta a la oferta para el postulante con fecha límite 2026-12-10

### Requirement: Antelación configurable por programa
El sistema MUST enviar un recordatorio por cada plazo pendiente en cada antelación configurada por el programa; por defecto 7 y 2 días antes para postulantes y becarios, y 72 y 24 horas antes para el comité. (RF-30, CA-63.1, CA-63.3)

#### Scenario: Antelación por defecto
- **GIVEN** un programa con antelaciones por defecto y una oferta que vence el 2026-12-10
- **WHEN** el postulante no ha respondido
- **THEN** recibe recordatorios el 2026-12-03 y el 2026-12-08

#### Scenario: Antelación propia del programa
- **GIVEN** un programa configurado con 10, 5 y 1 días
- **WHEN** un becario tiene un reporte académico pendiente con fecha límite 2027-03-20
- **THEN** recibe recordatorios el 2027-03-10, el 2027-03-15 y el 2027-03-19

### Requirement: Configuración de la antelación
El sistema MUST permitir al Coordinador responsable del programa, o a la Dirección, cambiar las antelaciones del programa con valores positivos y sin repetidos; el cambio MUST aplicarse a partir del día siguiente. (HU-63 FA-2)

#### Scenario: Cambio de antelación
- **GIVEN** un programa con antelaciones 7 y 2 días
- **WHEN** el Coordinador responsable las cambia a 10, 5 y 1 días el 2026-11-12
- **THEN** los recordatorios desde el 2026-11-13 usan 10, 5 y 1 días

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador responsable solo del programa A
- **WHEN** intenta cambiar las antelaciones del programa B
- **THEN** el sistema le niega el acceso

### Requirement: Sin recordatorio de tareas cumplidas
El sistema MUST NOT enviar un recordatorio si la tarea del plazo ya se cumplió o dejó de existir. (RD-21, CA-63.2)

#### Scenario: Oferta respondida antes del segundo recordatorio
- **GIVEN** una oferta que vence el 2026-12-10 con recordatorios a 7 y 2 días
- **WHEN** el postulante la acepta el 2026-12-05
- **THEN** no se envía el recordatorio del 2026-12-08

#### Scenario: Reporte enviado por la universidad
- **GIVEN** un becario cuyo reporte académico del periodo ya fue certificado por su universidad
- **WHEN** llega la fecha de un recordatorio del reporte
- **THEN** el becario no recibe el recordatorio

#### Scenario: Postulación retirada
- **GIVEN** una postulación con un documento rechazado pendiente de reemplazo
- **WHEN** el postulante retira la postulación
- **THEN** no recibe más recordatorios de subsanación

### Requirement: Contenido del recordatorio
Cada recordatorio MUST indicar qué vence, la fecha y hora límite, el tiempo restante y el enlace para cumplir la tarea, y MUST entregarse por los mismos canales que las notificaciones. (HU-63 paso 3, CA-63.4)

#### Scenario: Recordatorio de reporte académico
- **GIVEN** un reporte académico que vence el 2027-03-20 a las 23:59
- **WHEN** se envía el recordatorio de 7 días
- **THEN** el recordatorio indica "Reporte académico 2027-1", la fecha límite 2027-03-20 23:59, que faltan 7 días y el enlace para entregarlo

### Requirement: Recordatorios solo hacia el futuro
Si un plazo se crea con menos tiempo que la antelación más larga, el sistema MUST enviar solo los recordatorios cuyo momento todavía no pasó. (HU-63 FA-3)

#### Scenario: Plazo corto
- **GIVEN** un programa con antelaciones 7 y 2 días
- **WHEN** se emite el 2026-12-06 una oferta que vence el 2026-12-10
- **THEN** solo se envía el recordatorio del 2026-12-08

### Requirement: Sin recordatorios repetidos
El sistema MUST enviar a lo sumo un recordatorio por plazo y antelación, aun si el proceso diario se interrumpe y se reanuda. (HU-63 FA-4)

#### Scenario: Proceso reanudado
- **GIVEN** el proceso diario se interrumpió después de enviar el recordatorio de 7 días de una oferta
- **WHEN** el proceso se reanuda el mismo día
- **THEN** no se envía de nuevo ese recordatorio

### Requirement: Recordatorios al comité con pendientes
El sistema MUST recordar al evaluador antes del cierre de la revisión solo si tiene evaluaciones Asignadas o En borrador, indicando la cantidad pendiente; el recordatorio de 24 horas MUST ser de urgencia, con copia informativa al Coordinador. (HU-64, CA-64.2 a CA-64.4)

#### Scenario: Pendientes a 72 horas
- **GIVEN** una evaluadora con 3 evaluaciones En borrador a 72 horas del cierre
- **WHEN** corre el proceso de recordatorios
- **THEN** recibe un recordatorio con la cantidad 3

#### Scenario: Sin pendientes
- **GIVEN** un evaluador con todas sus evaluaciones Enviadas
- **WHEN** faltan 72 o 24 horas para el cierre
- **THEN** no recibe recordatorios

#### Scenario: Urgencia a 24 horas
- **GIVEN** un evaluador con 1 evaluación Asignada a 24 horas del cierre
- **WHEN** corre el proceso de recordatorios
- **THEN** recibe un recordatorio de urgencia
- **AND** el Coordinador del programa recibe una copia informativa

#### Scenario: Evaluación adicional por discrepancia
- **GIVEN** una evaluación adicional solicitada con fecha límite propia 2026-12-02
- **WHEN** se calculan sus recordatorios
- **THEN** se usan las horas de antelación respecto de 2026-12-02
