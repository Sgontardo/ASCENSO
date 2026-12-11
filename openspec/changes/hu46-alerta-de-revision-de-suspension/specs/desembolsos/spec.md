## ADDED Requirements

### Requirement: Alerta de la fecha de revisión de una suspensión
El sistema MUST notificar al Coordinador responsable cada suspensión Vigente cuya fecha de revisión llegó, con un enlace directo a la beca, generando una alerta en su panel y enviándole un correo con el becario, el programa, el motivo y los días suspendida; y MUST repetir el aviso mientras la suspensión siga Vigente y vencida. MUST NOT alertar suspensiones indefinidas ni resueltas. (RF-21, RN-19, HU-46)

#### Scenario: CA-46.1 Aviso el día exacto
- **GIVEN** una suspensión Vigente con fecha de revisión 2027-01-15
- **WHEN** corre el proceso el 2027-01-15
- **THEN** el Coordinador responsable recibe la alerta con enlace a la beca
- **AND** se registra RevisionDeSuspensionVencida

#### Scenario: Contenido del aviso
- **GIVEN** una suspensión vencida de un becario de un programa, con un motivo y 20 días de suspendida
- **WHEN** el sistema genera el aviso
- **THEN** la alerta y el correo contienen el becario, el programa, el motivo, "20 días suspendida" y el enlace a la beca

#### Scenario: Aún no vence
- **GIVEN** una suspensión Vigente con fecha de revisión 2027-01-15
- **WHEN** corre el proceso el 2027-01-14
- **THEN** no se genera ninguna alerta

#### Scenario: Proceso que no corrió el día de la revisión
- **GIVEN** una suspensión con fecha de revisión 2027-01-15 y un proceso que estuvo detenido hasta el 2027-01-18
- **WHEN** corre el proceso el 2027-01-18
- **THEN** el Coordinador recibe el primer aviso ese día

### Requirement: Suspensiones indefinidas o resueltas no se alertan
El sistema MUST NOT generar esta alerta para una suspensión marcada indefinida ni para una ya resuelta porque la beca fue reactivada o revocada. (HU-46 FA-1, FA-2)

#### Scenario: CA-46.2 Indefinida
- **GIVEN** una suspensión indefinida
- **WHEN** corre el proceso, en cualquier fecha
- **THEN** nunca se genera esta alerta

#### Scenario: CA-46.3 Resuelta por reactivación
- **GIVEN** una beca reactivada antes de su fecha de revisión
- **WHEN** corre el proceso en esa fecha
- **THEN** no se alerta

#### Scenario: Resuelta por revocación
- **GIVEN** una beca revocada mientras estaba suspendida con la revisión vencida
- **WHEN** corre el proceso
- **THEN** no se alerta y se detienen los avisos pendientes de esa beca

### Requirement: Repetición del aviso y escalamiento a la Dirección
Mientras la suspensión siga Vigente y vencida, el sistema MUST repetir el aviso al Coordinador cada 7 días (configurable) y, a partir del tercer aviso, MUST informar también a la Dirección. MUST NOT enviar más de un aviso por suspensión en el mismo día ni antes de cumplirse el intervalo. (HU-46 FA-3)

#### Scenario: CA-46.4 Repetición y escalamiento
- **GIVEN** una revisión vencida sin decisión durante 14 días
- **WHEN** el proceso corre el día de la revisión, 7 días después y 14 días después
- **THEN** el Coordinador recibió 3 avisos
- **AND** la Dirección fue informada con el tercero

#### Scenario: Sin aviso antes del intervalo
- **GIVEN** una suspensión que ya recibió su primer aviso
- **WHEN** el proceso corre los 6 días siguientes
- **THEN** no se genera un nuevo aviso

#### Scenario: Una sola alerta por día
- **GIVEN** una suspensión que ya recibió su aviso de hoy
- **WHEN** el proceso corre de nuevo el mismo día
- **THEN** no se genera un aviso duplicado

#### Scenario: Intervalo configurable
- **GIVEN** un intervalo de repetición configurado en 3 días
- **WHEN** el proceso corre a los 3 días del primer aviso
- **THEN** se genera el segundo aviso

### Requirement: Suspensión por pausa solicitada
Si la suspensión es de tipo pausa solicitada, la fecha de revisión MUST ser el fin de la pausa y el aviso MUST pedir al Coordinador verificar el estatus académico del becario para reactivar la beca. (HU-46 FA-5)

#### Scenario: FA-5 Fin de la pausa
- **GIVEN** una suspensión de tipo pausa solicitada que termina el 2027-06-30
- **WHEN** corre el proceso el 2027-06-30
- **THEN** el aviso indica que debe verificar el estatus académico del Becario para reactivar la beca

### Requirement: Posponer la fecha de revisión
Cuando Seguimiento informa que el Coordinador fijó una nueva fecha de revisión, el sistema MUST actualizar la fecha de la suspensión, MUST reiniciar la cuenta de avisos y MUST NOT avisar hasta la nueva fecha; la beca MUST seguir Suspendida. (HU-46 FA-4)

#### Scenario: FA-4 Posponer la revisión
- **GIVEN** una suspensión con la revisión vencida y un aviso ya enviado
- **WHEN** el sistema recibe FechaDeRevisionModificada con una fecha futura
- **THEN** no se generan avisos hasta esa fecha y la beca sigue Suspendida

#### Scenario: Nueva fecha para una suspensión indefinida
- **GIVEN** una suspensión indefinida
- **WHEN** el sistema recibe FechaDeRevisionModificada con una fecha
- **THEN** la suspensión pasa a alertarse desde esa fecha

#### Scenario: Posponer una suspensión ya resuelta
- **GIVEN** una suspensión resuelta
- **WHEN** el sistema recibe FechaDeRevisionModificada de esa suspensión
- **THEN** lo ignora y la suspensión sigue resuelta

### Requirement: El aviso no cambia el estado de la beca
El sistema MUST NOT cambiar el estado de la beca ni el de sus desembolsos al generar o repetir un aviso; la beca MUST seguir Suspendida hasta que el Coordinador decida. (HU-46, CA-46.5)

#### Scenario: CA-46.5 Sin cambio de estado
- **GIVEN** una revisión vencida sin decisión
- **WHEN** el proceso genera uno o más avisos
- **THEN** la beca sigue Suspendida y sus desembolsos siguen Detenidos

### Requirement: Seguimiento de las suspensiones desde los eventos de la beca
El sistema MUST registrar cada suspensión al recibir BecaSuspendida y MUST resolverla al recibir BecaReactivada o BecaRevocada; MUST procesar cada evento una sola vez por manejador y MUST ignorar un evento con una versión de estado anterior a la ya registrada. MUST avisar solo cuando la beca figure Suspendida en el servicio. (RNF de consistencia)

#### Scenario: Registro de la suspensión
- **GIVEN** un evento BecaSuspendida con fecha de revisión 2027-01-15
- **WHEN** el sistema lo procesa
- **THEN** queda registrada una suspensión Vigente con esa fecha de revisión

#### Scenario: Evento duplicado
- **GIVEN** un BecaSuspendida ya procesado
- **WHEN** llega de nuevo
- **THEN** no se crea una segunda suspensión

#### Scenario: Eventos fuera de orden
- **GIVEN** que BecaReactivada llega antes que el BecaSuspendida anterior
- **WHEN** corre el proceso
- **THEN** no se genera ninguna alerta, porque la beca no figura Suspendida en el servicio

### Requirement: Fallas del proceso diario
El proceso MUST procesar cada suspensión de forma independiente: la falla de una (por ejemplo, no poder obtener el Coordinador responsable) MUST NOT detener las demás ni contar un aviso que no se envió, y MUST reintentarse en la siguiente corrida. (RNF de procesamiento en segundo plano)

#### Scenario: Una suspensión falla y las demás se procesan
- **GIVEN** tres suspensiones vencidas, una cuyo Coordinador responsable no puede obtenerse
- **WHEN** corre el proceso
- **THEN** se generan los avisos de las otras dos
- **AND** la tercera no cuenta aviso y se reintenta en la siguiente corrida

### Requirement: Panel de alertas del Coordinador
El sistema MUST mostrar al Coordinador, en su panel, las alertas de revisión de suspensión de los programas a su cargo cuya suspensión siga Vigente; MUST NOT mostrar alertas de otros programas y MUST exigir sesión con verificación en dos pasos. (HU-46 paso 2, RN-12)

#### Scenario: Ver mis alertas
- **GIVEN** un Coordinador con dos programas a su cargo y alertas en tres programas
- **WHEN** abre su panel
- **THEN** ve solo las alertas vigentes de sus dos programas

#### Scenario: Alerta de una suspensión resuelta
- **GIVEN** una alerta cuya beca fue reactivada
- **WHEN** el Coordinador abre su panel
- **THEN** la alerta ya no aparece

#### Scenario: Sin permiso
- **GIVEN** un Becario, o un Coordinador sin verificación en dos pasos
- **WHEN** consulta las alertas
- **THEN** se le niega el acceso

### Requirement: Bitácora y notificación del aviso
Cada aviso MUST quedar en la bitácora con RevisionDeSuspensionVencida, la beca, la suspensión, el número de aviso, la fecha y la hora, con el sistema como actor, y MUST guardarse junto con la cuenta del aviso: si no puede registrarse, el aviso MUST NOT contarse. La notificación MUST enviarse solo si el aviso quedó guardado, y una falla al enviarla MUST NOT revertirlo. (RN-03, HU-46 Bitácora)

#### Scenario: Registro del aviso
- **GIVEN** un aviso generado
- **WHEN** queda guardado
- **THEN** la bitácora contiene RevisionDeSuspensionVencida con la beca, la suspensión, el número de aviso, la fecha y la hora

#### Scenario: Falla al registrar en la bitácora
- **GIVEN** un aviso por generar
- **WHEN** el registro en la bitácora no puede guardarse
- **THEN** el aviso no se cuenta y se reintenta en la siguiente corrida

#### Scenario: Falla de la notificación
- **GIVEN** un aviso guardado
- **WHEN** el envío del correo falla
- **THEN** el aviso se conserva y el correo se reintenta

### Requirement: Avisos para la suspensión vigente
El proceso diario y el panel MUST limitar los avisos a la suspensión cuyo identificador coincide con la suspensión vigente de la réplica financiera.

#### Scenario: Una suspensión anterior llega después de una segunda suspensión
- **GIVEN** una beca reactivada y suspendida de nuevo con otro suspensionId
- **WHEN** llega un evento tardío de la primera suspensión y se ejecuta el proceso diario
- **THEN** la primera suspensión no genera avisos ni aparece en el panel
