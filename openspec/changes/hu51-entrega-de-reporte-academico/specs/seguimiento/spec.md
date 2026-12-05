## ADDED Requirements

### Requirement: Otorgamiento de la beca al aceptarse la oferta
El sistema MUST crear una beca en estado Otorgada por cada oferta aceptada, con el identificador de beca asignado en la oferta, y MUST dejarla disponible para los demás servicios con su universidad y su periodo. Si el programa no exige compromiso, la beca MUST pasar de inmediato a Activa. Repetir la aceptación de una misma oferta MUST NOT crear otra beca. (INV-BEC-13, INV-BEC-14, RN-03)

#### Scenario: Oferta de un programa con compromiso
- **GIVEN** una oferta aceptada de un programa que exige compromiso
- **WHEN** el sistema recibe la aceptación
- **THEN** existe una beca Otorgada con el identificador asignado en la oferta
- **AND** se registra BecaOtorgada con su universidad y su periodo

#### Scenario: Oferta de un programa sin compromiso
- **GIVEN** una oferta aceptada de un programa que no exige compromiso
- **WHEN** el sistema recibe la aceptación
- **THEN** la beca queda Activa de inmediato
- **AND** se registran BecaOtorgada y BecaActivada

#### Scenario: Aceptación repetida
- **GIVEN** una beca ya creada para una oferta
- **WHEN** el sistema recibe de nuevo la aceptación de esa oferta
- **THEN** no se crea otra beca y no se repite ningún evento

#### Scenario: Universidad o periodo sin resolver
- **GIVEN** una oferta aceptada cuya universidad o cuyo periodo no pueden determinarse todavía
- **WHEN** el sistema recibe la aceptación
- **THEN** no la da por procesada, la reintenta y, agotados los reintentos, alerta

### Requirement: Activación de la beca con el compromiso aprobado
El sistema MUST activar una beca Otorgada cuando el compromiso del becario queda aprobado, y la activación inicial MUST contarse como el primer periodo cubierto de la duración de la beca. Activar una beca ya Activa MUST NOT cambiar nada ni repetir el evento. Si el compromiso aprobado llega antes de que exista la beca, el sistema MUST NOT descartarlo: MUST reintentarlo hasta que la beca exista. (INV-BEC-14)

#### Scenario: Compromiso aprobado
- **GIVEN** una beca Otorgada de un programa con compromiso
- **WHEN** se aprueba el compromiso
- **THEN** la beca queda Activa y se registra BecaActivada

#### Scenario: Primer periodo cubierto
- **GIVEN** una beca de 4 periodos que se activa
- **WHEN** queda Activa
- **THEN** cuenta 1 periodo cubierto y admite hasta 3 renovaciones

#### Scenario: Activación repetida
- **GIVEN** una beca Activa
- **WHEN** llega otra vez la aprobación del compromiso
- **THEN** no cambia nada y no se registra otro evento

#### Scenario: Compromiso antes que la beca
- **GIVEN** un compromiso aprobado de una beca que aún no existe
- **WHEN** el sistema lo recibe
- **THEN** no lo da por procesado y lo reintenta hasta que la beca exista

### Requirement: Estado de la beca para los demás servicios
El sistema MUST informar a los servicios autorizados el becario y el estado vigente de una beca, con el nombre exacto del estado (Otorgada, Activa, Renovada, Suspendida, Concluida o Revocada), y MUST NOT modificar nada al consultarlo. Si la beca no existe MUST informarlo sin inventar un estado. (RN-26)

#### Scenario: Consulta de una beca activa
- **GIVEN** una beca Activa
- **WHEN** el servicio de pagos consulta su estado
- **THEN** recibe el becario y el estado "Activa"

#### Scenario: Beca inexistente
- **GIVEN** un identificador de beca que no existe
- **WHEN** se consulta su estado
- **THEN** el sistema informa que no existe

#### Scenario: Consulta sin autorización
- **GIVEN** una persona que no es un servicio autorizado
- **WHEN** consulta el estado de una beca
- **THEN** el sistema le niega el acceso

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
Cada entrega MUST quedar en la bitácora con el actor, la beca, el periodo, la fecha y la hora mediante ReporteAcademicoRecibido (y ReporteAcademicoTardio si aplica), guardada junto con el cambio: si no puede registrarse, la entrega MUST NOT confirmarse. Los registros MUST NOT poder editarse ni eliminarse. El sistema MUST confirmar la entrega al Becario y MUST notificar al Coordinador si fue tardía; una falla al notificar MUST NOT revertir la entrega. Después de guardar el reporte, el sistema MUST dejarlo disponible para su evaluación de permanencia. (RN-03)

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

### Requirement: Cambios de estado de la beca con registro y orden
Todo cambio de estado de la beca MUST registrarse con el actor o el origen, la fecha y la hora, y MUST avisar a los demás servicios con un número de versión creciente por beca para que descarten avisos fuera de orden. Las becas Concluida y Revocada MUST NOT admitir ninguna transición posterior. (INV-BEC-01, INV-BEC-02, INV-BEC-12, RN-19)

#### Scenario: Aviso con versión
- **GIVEN** una beca que pasa de Otorgada a Activa
- **WHEN** se publica el cambio
- **THEN** el aviso lleva una versión mayor que la del aviso anterior de esa beca

#### Scenario: Estado final
- **GIVEN** una beca Concluida o Revocada
- **WHEN** cualquier operación intenta cambiar su estado
- **THEN** el sistema la rechaza y la beca no cambia
