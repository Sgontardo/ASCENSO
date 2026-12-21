# recordatorios Specification

## Purpose

Recordar a postulantes, becarios y miembros del comité los plazos que vencen, con la antelación de cada programa, una sola vez por antelación (Área 6, HU-63 y HU-64).

## Requirements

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

### Requirement: Recordatorios al comité con pendientes
El sistema MUST recordar a cada evaluador, con la antelación del comité de su programa (por defecto 72 y 24 horas antes del cierre de la revisión), solo si tiene evaluaciones Asignadas o En borrador, indicando la cantidad pendiente. Cada recordatorio MUST registrarse como RecordatorioAlComiteEnviado. (RF-31, HU-64 pasos 2 y 4, CA-64.2)

#### Scenario: CA-64.2 Pendientes a 72 horas
- **GIVEN** una evaluadora con 3 evaluaciones En borrador a 72 horas del cierre
- **WHEN** corre el proceso de recordatorios
- **THEN** recibe un recordatorio con la cantidad 3
- **AND** se registra RecordatorioAlComiteEnviado

#### Scenario: Pendientes que bajan antes del recordatorio
- **GIVEN** un evaluador con 4 evaluaciones Asignadas
- **WHEN** envía 3 de ellas antes del recordatorio de 72 horas
- **THEN** el recordatorio indica la cantidad 1

### Requirement: Sin recordatorios al comité sin pendientes
El sistema MUST NOT enviar recordatorios a un evaluador que ya envió todas sus evaluaciones del ciclo. (RD-21, HU-64 FA-1, CA-64.3)

#### Scenario: CA-64.3 Sin pendientes
- **GIVEN** un evaluador con todas sus evaluaciones Enviadas
- **WHEN** faltan 72 o 24 horas para el cierre
- **THEN** no recibe recordatorios

#### Scenario: Evaluador desactivado
- **GIVEN** un evaluador con 2 evaluaciones Asignadas
- **WHEN** la Dirección lo desactiva y sus evaluaciones se anulan
- **THEN** no recibe recordatorios de ese ciclo

### Requirement: Urgencia a 24 horas
El recordatorio de la última antelación (por defecto 24 horas) MUST marcarse como urgente y MUST enviar una copia informativa al Coordinador del programa. (HU-64 paso 3, CA-64.4)

#### Scenario: CA-64.4 Urgencia a 24 horas
- **GIVEN** un evaluador con 1 evaluación Asignada a 24 horas del cierre
- **WHEN** corre el proceso de recordatorios
- **THEN** recibe un recordatorio de urgencia
- **AND** el Coordinador del programa recibe una copia informativa

### Requirement: Fecha límite propia de una evaluación adicional
Una evaluación adicional solicitada por discrepancia MUST usar su propia fecha límite para el aviso y para calcular sus recordatorios. (HU-64 FA-3)

#### Scenario: FA-3 Evaluación adicional por discrepancia
- **GIVEN** una evaluación adicional solicitada con fecha límite propia 2026-12-02
- **WHEN** se calculan su aviso y sus recordatorios
- **THEN** el aviso indica 2026-12-02
- **AND** las horas de antelación se cuentan respecto de 2026-12-02

### Requirement: Antelación del comité configurable
El sistema MUST permitir al Coordinador responsable del programa, o a la Dirección, cambiar las horas de antelación del comité del programa con valores positivos y sin repetidos. (HU-64 FA-4)

#### Scenario: FA-4 Cambio de horas de antelación
- **GIVEN** un programa con antelación del comité de 72 y 24 horas
- **WHEN** el Coordinador responsable la cambia a 48 y 12 horas
- **THEN** los recordatorios siguientes al comité de ese programa se envían a 48 y 12 horas del cierre

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador responsable solo del programa A
- **WHEN** intenta cambiar la antelación del comité del programa B
- **THEN** el sistema le niega el acceso

### Requirement: Anulación de plazos del comité al desactivar un usuario
Cuando Comunicaciones reciba el evento `UsuarioDesactivado` de Administración, MUST anular todos los plazos `RevisionDelComite` en estado `Pendiente` cuyo responsable sea el usuario desactivado, en cualquier programa o ciclo, y MUST NOT modificar los plazos de otros responsables ni plazos de otros tipos. La operación MUST ser idempotente ante entregas repetidas del mismo evento y MUST impedir recordatorios o avisos posteriores sobre los plazos anulados. (HU-64, HU-75, RD-21)

#### Scenario: Evaluador desactivado
- **GIVEN** una evaluadora con un plazo `RevisionDelComite` en estado `Pendiente`
- **WHEN** Comunicaciones recibe `UsuarioDesactivado` con su `usuarioId`
- **THEN** el plazo queda en estado `Anulado`
- **AND** se registra `PlazoAnulado` en la bitácora y el outbox de Comunicaciones
- **AND** el plazo ya no es considerado por los trabajos de avisos y recordatorios del comité

#### Scenario: Varios plazos del mismo evaluador
- **GIVEN** un evaluador con plazos `RevisionDelComite` pendientes en más de un programa o ciclo
- **WHEN** Comunicaciones recibe `UsuarioDesactivado` con su `usuarioId`
- **THEN** todos los plazos `RevisionDelComite` pendientes de ese evaluador quedan en estado `Anulado`

#### Scenario: Evento duplicado
- **GIVEN** un evento `UsuarioDesactivado` ya procesado y sus plazos en estado `Anulado`
- **WHEN** se entrega de nuevo el mismo `eventoId`
- **THEN** no se registran nuevos eventos de bitácora ni mensajes de outbox
- **AND** los plazos permanecen en estado `Anulado`

#### Scenario: No afecta a otros responsables
- **GIVEN** otro evaluador con un plazo `RevisionDelComite` en estado `Pendiente`
- **WHEN** Comunicaciones recibe `UsuarioDesactivado` de un evaluador distinto
- **THEN** el plazo del otro evaluador permanece en estado `Pendiente`

### Requirement: Plazos de reporte académico y renovación desde eventos del Área 5
`Ascenso.Comunicaciones` MUST proyectar las becas vigentes y abrir plazos `ReporteAcademico` (a las 23:59 hora Fundación con el código de periodo) ante `PeriodoDeReporteAbierto` y `VentanaDeRenovacion` ante `VentanaDeRenovacionAbierta`, sin reabrir plazos cumplidos. `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad` y `RenovacionSolicitada` MUST cumplir el plazo correspondiente. (RF-30, HU-63, CA-63.4, CA-63.5)

#### Scenario: PeriodoDeReporteAbierto abre plazo con fecha inclusiva 23:59 y código de periodo
- **GIVEN** una beca vigente proyectada en `comunicaciones.beca_vigente_para_plazos`
- **WHEN** llega `PeriodoDeReporteAbierto` con `periodo = "2027-1"` y `fechaLimiteDeEntrega = "2027-03-20"`
- **THEN** se abre un plazo `ReporteAcademico` con `Periodo = "2027-1"` y `FechaLimite` a las 23:59 en hora de la Fundación, y el recordatorio muestra `"Reporte académico 2027-1"`

#### Scenario: Reporte recibido, tardío o certificado por universidad cumple el plazo sin recordatorios posteriores
- **GIVEN** un plazo `ReporteAcademico` pendiente para una beca y periodo académico
- **WHEN** llega `ReporteAcademicoRecibido`, `ReporteAcademicoTardio` o `ReporteAcademicoCertificadoPorUniversidad` para esa beca y periodo
- **THEN** el plazo pasa a `Cumplido` y el proceso diario no envía recordatorios posteriores (CA-63.5)

#### Scenario: VentanaDeRenovacionAbierta abre plazo reprogramable y RenovacionSolicitada lo cumple
- **GIVEN** una beca vigente en el programa A
- **WHEN** llega `VentanaDeRenovacionAbierta` y posteriormente llega `RenovacionSolicitada` para esa beca y periodo
- **THEN** primero se abre o reprograma el plazo `VentanaDeRenovacion` y luego queda `Cumplido`, impidiendo recordatorios posteriores

#### Scenario: Reenvío de apertura no reabre un plazo ya cumplido
- **GIVEN** un plazo `ReporteAcademico` o `VentanaDeRenovacion` ya en estado `Cumplido`
- **WHEN** llega nuevamente `PeriodoDeReporteAbierto` o una nueva versión de `VentanaDeRenovacionAbierta`
- **THEN** no se abre ningún plazo pendiente nuevo para esa beca y periodo

### Requirement: Anulación de plazos pendientes del becario al revocar o concluir la beca
Cuando `Ascenso.Comunicaciones` reciba `BecaRevocada` o `BecaConcluida`, MUST anular todos los plazos `Pendiente` del becario afectado (`Compromiso`, `ReporteAcademico` y `VentanaDeRenovacion`), marcar la beca como no vigente en la proyección local e impedir recordatorios posteriores, sin afectar a otros becarios ni plazos del comité. (RF-30, HU-63, RD-21)

#### Scenario: BecaRevocada anula todos los plazos pendientes del becario
- **GIVEN** un becario con plazos `Compromiso`, `ReporteAcademico` y `VentanaDeRenovacion` en estado `Pendiente`
- **WHEN** llega `BecaRevocada` con su `becarioId` y `becaId`
- **THEN** todos esos plazos quedan en estado `Anulado`, la beca queda no vigente y el proceso diario no envía recordatorios

#### Scenario: BecaConcluida anula plazos pendientes y evita abrir nuevos en aperturas futuras
- **GIVEN** un becario con un plazo pendiente y su beca vigente en la proyección local
- **WHEN** llega `BecaConcluida` y posteriormente llega una nueva apertura `PeriodoDeReporteAbierto`
- **THEN** el plazo pendiente queda `Anulado` y no se abre un nuevo plazo para la beca concluida

#### Scenario: Revocación no afecta plazos de otros becarios ni del comité
- **GIVEN** otro becario con plazo pendiente y un evaluador con plazo `RevisionDelComite` pendiente
- **WHEN** llega `BecaRevocada` para un becario distinto
- **THEN** los plazos del otro becario y del evaluador permanecen en estado `Pendiente`
