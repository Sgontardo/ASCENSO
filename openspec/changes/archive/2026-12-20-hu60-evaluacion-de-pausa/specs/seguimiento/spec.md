## ADDED Requirements

### Requirement: Bandeja de pausas por evaluar
El sistema MUST mostrar al Coordinador responsable cada solicitud de pausa Pendiente con el motivo, las fechas, la duración frente al máximo, el justificante y el indicador de programados del periodo o su indisponibilidad temporal (D14). MUST NOT mostrar casos de becarios con conflicto declarado. (RN-02)

#### Scenario: Descarga privada del justificante
- **GIVEN** una solicitud pendiente visible para el Coordinador
- **WHEN** descarga el justificante
- **THEN** recibe el documento con Cache-Control no-store sin conocer la ruta de almacenamiento

#### Scenario: D14 no disponible
- **WHEN** la consulta financiera no responde
- **THEN** la bandeja sigue disponible con detalleFinancieroDisponible falso y hayProgramados null

#### Scenario: Solicitud completa
- **GIVEN** una solicitud de pausa Pendiente
- **WHEN** el Coordinador abre la bandeja
- **THEN** ve el motivo, las fechas, la duración frente al máximo y el justificante

### Requirement: Aprobar una pausa
El sistema MUST permitir al Coordinador aprobar una solicitud Pendiente de una beca Activa o Renovada, MUST registrar PausaAprobada y, en la fecha de inicio (de inmediato si es hoy), MUST suspender la beca con tipo pausa solicitada, la acción esperada "presentar constancia de reincorporación y matrícula al terminar la pausa" y fecha de revisión igual a la fecha de fin. MUST aplicar la pausa una sola vez. (RF-27, RN-21, INV-BEC-11)

#### Scenario: Aprobación tardía
- **GIVEN** el inicio ya pasó y el fin es posterior al día local
- **WHEN** se aprueba
- **THEN** se suspende de inmediato sin efectos retroactivos

#### Scenario: Fallo al suspender
- **WHEN** falla la suspensión de una aprobación inmediata o el fin ya no es futuro
- **THEN** la solicitud permanece Pendiente sin registrar eventos

#### Scenario: CA-60.1 Inicio inmediato
- **GIVEN** una solicitud Pendiente con inicio hoy y fin 2027-06-30
- **WHEN** el Coordinador la aprueba
- **THEN** la beca queda Suspendida con tipo pausa solicitada y fecha de revisión 2027-06-30
- **AND** se registran PausaAprobada y BecaSuspendida

#### Scenario: CA-60.2 Inicio futuro
- **GIVEN** una solicitud con inicio 2027-03-01
- **WHEN** se aprueba el 2027-02-20
- **THEN** la beca sigue Activa hasta el 2027-03-01 y ese día queda Suspendida

#### Scenario: La pausa se aplica una sola vez
- **GIVEN** una pausa aprobada ya aplicada
- **WHEN** el proceso diario se ejecuta otra vez
- **THEN** no se aplica de nuevo ni se repite el evento

### Requirement: La pausa no concluye, no revoca y no es incumplimiento
Una pausa aprobada MUST NOT concluir ni revocar la beca, MUST NOT contarse como incumplimiento ni afectar la renovación, y MUST dejar el presupuesto comprometido intacto. (CA-60.3, RN-21, RN-19)

#### Scenario: CA-60.3 No concluye la beca
- **GIVEN** una pausa aprobada
- **WHEN** se consulta la beca
- **THEN** no está Concluida ni Revocada y su presupuesto comprometido no cambia

#### Scenario: Pausa no es incumplimiento
- **GIVEN** una beca en pausa aprobada
- **WHEN** se evalúa el historial de la beca
- **THEN** la pausa no aparece como consecuencia por incumplimiento

### Requirement: Rechazar una pausa con motivo
El sistema MUST exigir motivo para rechazar una solicitud; al rechazarla MUST cambiarla a Rechazada, MUST registrar PausaRechazada y MUST notificar el motivo al Becario, sin cambiar la beca. (FA-1, FA-2)

#### Scenario: CA-60.4 Rechazo
- **GIVEN** una solicitud Pendiente
- **WHEN** el Coordinador la rechaza con motivo
- **THEN** la beca no cambia y el Becario recibe el motivo

#### Scenario: Rechazo sin motivo
- **GIVEN** una solicitud Pendiente
- **WHEN** el Coordinador la rechaza sin motivo
- **THEN** el sistema no lo registra

### Requirement: La beca cambió antes del inicio
Si antes de la fecha de inicio la beca fue suspendida por otra causa, revocada o concluida, el sistema MUST NOT aplicar la pausa e MUST informar al Coordinador. (FA-3)

#### Scenario: Beca revocada antes del inicio
- **GIVEN** una pausa aprobada con inicio futuro y una beca que se revoca antes
- **WHEN** llega la fecha de inicio
- **THEN** la pausa no se aplica y el Coordinador es informado

#### Scenario: Beca suspendida por otra causa
- **GIVEN** una pausa aprobada con inicio futuro y una beca suspendida por incumplimiento
- **WHEN** llega la fecha de inicio
- **THEN** la pausa no se aplica y el Coordinador es informado

### Requirement: Efectos financieros de la aplicación de una pausa
Al aplicar la pausa, el sistema MUST publicar BecaSuspendida con el tipo, la acción esperada, la fecha de revisión, la versión y la hora, y MUST NOT detener pagos de forma síncrona: el servicio de pagos reacciona por el evento y notifica al Administrador financiero. (Decisión 5)

#### Scenario: Privacidad del motivo
- **WHEN** se aprueba la solicitud y se aplica la suspensión
- **THEN** los eventos y la bitácora usan la justificación operativa sin motivo privado, documento ni ruta

#### Scenario: Suspensión publicada
- **GIVEN** una pausa que se aplica
- **WHEN** el cambio se confirma
- **THEN** se publica BecaSuspendida con tipo pausa solicitada, acción esperada, fecha de revisión, versión y hora

### Requirement: Autorización del Coordinador para evaluar pausas
El sistema MUST permitir decidir solo al Coordinador responsable del programa con verificación en dos pasos y sin conflicto declarado con el becario. Dos decisiones simultáneas sobre la misma beca MUST serializarse. (RD-23, RN-02)

#### Scenario: Conflicto declarado
- **GIVEN** un Coordinador con conflicto declarado con el Becario
- **WHEN** consulta la bandeja o intenta acceder directamente
- **THEN** la solicitud se oculta y se deniegan descarga, aprobación y rechazo

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador sin asignación al programa
- **WHEN** intenta aprobar o rechazar
- **THEN** el sistema le niega el acceso

### Requirement: Bitácora y notificación de la evaluación de pausas
Cada decisión y aplicación MUST registrarse en la bitácora inmutable junto con el cambio mediante PausaAprobada, PausaRechazada o BecaSuspendida (tipo pausa). El sistema MUST notificar al Becario lo que debe presentar al regresar (el aviso a finanzas ocurre por reacción a `BecaSuspendida` en Área 4/Comunicaciones); una falla al notificar MUST NOT revertir la decisión. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** una pausa aprobada
- **WHEN** se guarda
- **THEN** la bitácora contiene PausaAprobada con el Coordinador, la beca, las fechas, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** una decisión registrada
- **WHEN** falla el envío de la notificación
- **THEN** la decisión queda guardada y la notificación se reintenta
