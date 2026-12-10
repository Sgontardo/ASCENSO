## ADDED Requirements

### Requirement: Plazos cubiertos por recordatorios
El sistema MUST mantener un plazo pendiente, con su responsable y su fecha límite, para cada una de estas tareas: cierre del ciclo con postulación en preparación, fecha límite de subsanación con documento rechazado, respuesta a la oferta, entrega del compromiso, entrega del reporte académico y cierre de la ventana de renovación. (RF-30, RN-14, HU-63)

#### Scenario: Plazo de respuesta a una oferta
- **GIVEN** una oferta de beca emitida con fecha límite 2026-12-10
- **WHEN** el sistema registra la oferta
- **THEN** existe un plazo pendiente de respuesta a la oferta para el postulante con fecha límite 2026-12-10

#### Scenario: Plazo de subsanación
- **GIVEN** una postulación En verificación
- **WHEN** el Coordinador rechaza un documento con fecha límite de subsanación 2026-12-01
- **THEN** existe un plazo pendiente de subsanación para el postulante con fecha límite 2026-12-01

### Requirement: Antelación configurable por programa
El sistema MUST enviar un recordatorio por cada plazo pendiente en cada día de antelación configurado por el programa del plazo; si el programa no configuró antelaciones, MUST usar 7 y 2 días antes. (RF-30, CA-63.1, CA-63.3)

#### Scenario: CA-63.1 Antelación por defecto
- **GIVEN** un programa con las antelaciones por defecto y una oferta que vence el 2026-12-10
- **WHEN** el postulante no ha respondido
- **THEN** recibe recordatorios el 2026-12-03 y el 2026-12-08

#### Scenario: CA-63.3 Antelación propia del programa
- **GIVEN** un programa configurado con 10, 5 y 1 días
- **WHEN** un becario tiene un reporte académico pendiente con fecha límite 2027-03-20
- **THEN** recibe recordatorios el 2027-03-10, el 2027-03-15 y el 2027-03-19

### Requirement: Configuración de la antelación
El sistema MUST permitir al Coordinador responsable del programa, o a la Dirección, cambiar los días de antelación del programa con valores positivos y sin repetidos. El cambio MUST aplicarse a partir del día siguiente. Un Coordinador MUST NOT poder cambiar la antelación de un programa del que no es responsable. (HU-63 FA-2)

#### Scenario: FA-2 Cambio de antelación
- **GIVEN** un programa con antelaciones 7 y 2 días
- **WHEN** el Coordinador responsable las cambia a 10, 5 y 1 días el 2026-11-12
- **THEN** los recordatorios del 2026-11-12 siguen usando 7 y 2 días
- **AND** los recordatorios desde el 2026-11-13 usan 10, 5 y 1 días

#### Scenario: Antelación inválida
- **GIVEN** un programa con antelaciones 7 y 2 días
- **WHEN** el Coordinador intenta configurar 5, 5 y 0 días
- **THEN** el sistema rechaza el cambio y conserva 7 y 2 días

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador responsable solo del programa A
- **WHEN** intenta cambiar las antelaciones del programa B
- **THEN** el sistema le niega el acceso

### Requirement: Sin recordatorio de tareas cumplidas
El sistema MUST NOT enviar un recordatorio si la tarea del plazo ya se cumplió o dejó de existir. El reporte académico MUST darse por cumplido tanto con el reporte del becario como con el que envía la universidad. (RD-21, HU-63 FA-1, CA-63.2, CA-63.5)

#### Scenario: CA-63.2 Oferta respondida antes del segundo recordatorio
- **GIVEN** una oferta que vence el 2026-12-10 con recordatorios a 7 y 2 días
- **WHEN** el postulante la acepta el 2026-12-05
- **THEN** no se envía el recordatorio del 2026-12-08

#### Scenario: CA-63.5 Reporte enviado por la universidad
- **GIVEN** un becario cuyo reporte académico del periodo ya fue enviado por su universidad
- **WHEN** llega la fecha de un recordatorio del reporte
- **THEN** el becario no recibe el recordatorio

#### Scenario: FA-1 Postulación retirada
- **GIVEN** una postulación con un documento rechazado pendiente de reemplazo
- **WHEN** el postulante retira la postulación
- **THEN** no recibe más recordatorios de subsanación

#### Scenario: Renovación ya solicitada
- **GIVEN** un becario con la ventana de renovación abierta hasta el 2027-02-15
- **WHEN** solicita la renovación el 2027-02-01
- **THEN** no recibe el recordatorio del 2027-02-13

### Requirement: Contenido del recordatorio
Cada recordatorio MUST indicar qué vence, la fecha y hora límite, el tiempo restante y el enlace para cumplir la tarea, y MUST entregarse por los mismos canales que las notificaciones de los hitos. (HU-63 paso 3, CA-63.4)

#### Scenario: CA-63.4 Recordatorio de reporte académico
- **GIVEN** un reporte académico que vence el 2027-03-20 a las 23:59
- **WHEN** se envía el recordatorio de 7 días
- **THEN** el recordatorio indica "Reporte académico 2027-1", la fecha límite 2027-03-20 23:59, que faltan 7 días y el enlace para entregarlo
- **AND** llega por correo y al centro de notificaciones del becario

### Requirement: Recordatorios solo hacia el futuro
Si un plazo se crea con menos tiempo que la antelación más larga, el sistema MUST enviar solo los recordatorios cuyo momento todavía no pasó. (HU-63 FA-3)

#### Scenario: FA-3 Plazo corto
- **GIVEN** un programa con antelaciones 7 y 2 días
- **WHEN** se emite el 2026-12-06 una oferta que vence el 2026-12-10
- **THEN** solo se envía el recordatorio del 2026-12-08

### Requirement: Sin recordatorios repetidos
El sistema MUST enviar a lo sumo un recordatorio por plazo y antelación, aun si el proceso diario se interrumpe y se reanuda. Cada recordatorio enviado MUST registrarse como RecordatorioEnviado. (HU-63 FA-4, paso 4)

#### Scenario: FA-4 Proceso reanudado
- **GIVEN** el proceso diario se interrumpió después de enviar el recordatorio de 7 días de una oferta
- **WHEN** el proceso se reanuda el mismo día
- **THEN** no se envía de nuevo ese recordatorio

#### Scenario: Registro del recordatorio
- **GIVEN** una oferta pendiente que vence en 7 días
- **WHEN** el proceso diario envía su recordatorio
- **THEN** se registra RecordatorioEnviado con el plazo, el destinatario y la antelación
