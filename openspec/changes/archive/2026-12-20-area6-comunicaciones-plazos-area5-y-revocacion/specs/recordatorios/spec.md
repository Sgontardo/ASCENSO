## ADDED Requirements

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
