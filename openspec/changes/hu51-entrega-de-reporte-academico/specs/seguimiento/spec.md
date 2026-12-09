## ADDED Requirements

### Requirement: Apertura del seguimiento académico de cada periodo
Al abrirse el periodo de reporte, el sistema MUST abrir un seguimiento académico con su fecha límite de entrega por cada beca Activa, Renovada o Suspendida que cubre ese periodo. MUST abrir uno solo por beca y periodo, aunque la apertura se repita. (INV-SEG, RN-14)

#### Scenario: Apertura del periodo
- **GIVEN** becas Activa, Renovada y Suspendida que cubren 2026-2 y una beca Concluida
- **WHEN** se abre el periodo de reporte de 2026-2
- **THEN** cada una de las tres becas tiene su seguimiento con la fecha límite
- **AND** la Concluida no tiene seguimiento

#### Scenario: Apertura repetida
- **GIVEN** un seguimiento ya abierto para una beca y un periodo
- **WHEN** llega otra vez la apertura de ese periodo
- **THEN** no se crea otro seguimiento

### Requirement: Reporte académico completo del becario
El sistema MUST registrar el reporte de un periodo solo con promedio dentro de la escala de su universidad, materias aprobadas y reprobadas enteras no negativas, estado de matrícula (inscrito, no inscrito o retirado), todas las condiciones obligatorias del programa con su valor según su tipo, y las constancias de notas y de inscripción. El reporte MUST quedar Recibido con origen Becario. (RF-24, INV-SEG-01, RD-01)

#### Scenario: CA-51.1 Entrega a tiempo
- **GIVEN** una fecha límite 2027-02-15
- **WHEN** el Becario entrega el 2027-02-10 promedio 16,5/20, 6 aprobadas, 0 reprobadas, inscrito, con sus constancias
- **THEN** el reporte queda Recibido sin marca de tardía
- **AND** se registra ReporteAcademicoRecibido

#### Scenario: CA-51.3 Promedio fuera de rango
- **GIVEN** una escala 0–20
- **WHEN** el Becario ingresa promedio 21
- **THEN** el sistema lo rechaza y señala el rango esperado

#### Scenario: CA-51.4 Condición obligatoria faltante
- **GIVEN** un programa que exige 40 horas de servicio como condición obligatoria
- **WHEN** el Becario no las informa
- **THEN** el reporte no se guarda y se señala la condición faltante

#### Scenario: FA-2 Varios campos inválidos
- **GIVEN** un reporte con materias reprobadas negativas y sin constancia de inscripción
- **WHEN** el Becario lo envía
- **THEN** el sistema señala cada campo con el tipo o el rango esperado y no guarda nada

#### Scenario: Sin beca que cubra el periodo
- **GIVEN** un Becario cuya beca no cubrió el periodo elegido
- **WHEN** intenta entregar el reporte de ese periodo
- **THEN** el sistema lo rechaza e informa el motivo

### Requirement: Entrega tardía
El sistema MUST aceptar el reporte entregado después de la fecha límite, MUST marcarlo con Entrega tardía, MUST registrar ReporteAcademicoTardio y MUST alertar al Coordinador. La fecha límite MUST compararse con la hora del servidor. (RN-14, INV-SEG-02)

#### Scenario: CA-51.2 Entrega tardía
- **GIVEN** una fecha límite 2027-02-15
- **WHEN** el Becario entrega el 2027-02-18
- **THEN** el reporte se acepta con la marca Entrega tardía
- **AND** el Coordinador recibe la alerta

### Requirement: Reporte ya certificado por la universidad
Si la universidad ya certificó el reporte del periodo, el sistema MUST mostrar al Becario el reporte certificado, MUST NOT pedirle uno nuevo y MUST pedirle solo las condiciones propias del programa que la universidad no informa. (RD-17)

#### Scenario: FA-3 Complementar lo que la universidad no informa
- **GIVEN** un reporte certificado por la universidad y un programa que exige horas de servicio
- **WHEN** el Becario abre su reporte del periodo
- **THEN** ve el reporte certificado y solo se le piden las horas de servicio

### Requirement: Corrección del reporte antes de la evaluación
El sistema MUST permitir al Becario reemplazar su reporte mientras no haya sido evaluado y MUST conservar la versión anterior. Después de evaluado MUST NOT permitir el reemplazo: la corrección se pide al Coordinador. (INV-SEG-04)

#### Scenario: FA-4 Reemplazo antes de evaluar
- **GIVEN** un reporte Recibido que aún no fue evaluado
- **WHEN** el Becario entrega uno corregido
- **THEN** el nuevo reporte es el vigente y el anterior se conserva

#### Scenario: Reemplazo después de evaluar
- **GIVEN** un reporte ya evaluado
- **WHEN** el Becario intenta reemplazarlo
- **THEN** el sistema no lo permite e indica que lo pida al Coordinador

### Requirement: Constancias en el almacenamiento de la Fundación
Las constancias MUST guardarse en el servicio de archivos de la Fundación asociadas a la beca y al periodo; el reporte MUST guardar solo su referencia. Un archivo con formato inválido MUST rechazarse sin guardar el reporte. (CA-51.5, RD-01)

#### Scenario: CA-51.5 Constancias guardadas
- **GIVEN** un reporte recibido
- **WHEN** se revisan sus constancias
- **THEN** están en el servicio de archivos asociadas a la beca y al periodo

#### Scenario: Archivo con formato inválido
- **GIVEN** una constancia con un formato no permitido
- **WHEN** el Becario envía el reporte
- **THEN** el sistema lo rechaza e indica los formatos admitidos

### Requirement: Acceso del Becario únicamente a su beca
El sistema MUST permitir entregar y consultar el reporte solo al Becario titular de la beca, a partir de su sesión, y MUST negar cualquier otro acceso sin modificar nada. (RD-23, RNF de confidencialidad)

#### Scenario: Reporte de la beca de otra persona
- **GIVEN** un Becario autenticado
- **WHEN** intenta entregar o consultar el reporte de la beca de otro becario
- **THEN** el sistema le niega el acceso

### Requirement: Bitácora y notificación de la entrega
Cada entrega MUST registrarse en la bitácora inmutable junto con el cambio mediante ReporteAcademicoRecibido (y ReporteAcademicoTardio si aplica); si la bitácora falla, la entrega MUST NOT confirmarse. El sistema MUST confirmar al Becario, notificar al Coordinador si fue tardía (sin revertir la entrega si falla el aviso) y dejar el reporte disponible para evaluación. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** un Becario que entrega su reporte
- **WHEN** el reporte se guarda
- **THEN** la bitácora contiene ReporteAcademicoRecibido con el Becario, la beca, el periodo, la fecha y la hora

#### Scenario: Falla al registrar en bitácora
- **GIVEN** un Becario que entrega su reporte
- **WHEN** el registro en la bitácora no puede guardarse
- **THEN** el reporte no queda guardado y la operación informa el error

#### Scenario: Entrega rechazada no deja rastro
- **GIVEN** un reporte rechazado por un campo inválido
- **WHEN** termina la operación
- **THEN** no hay fila de bitácora ni notificación

#### Scenario: Falla de la notificación
- **GIVEN** un Becario que entrega su reporte
- **WHEN** falla el envío de la confirmación o de la alerta
- **THEN** el reporte queda guardado y la notificación se reintenta
