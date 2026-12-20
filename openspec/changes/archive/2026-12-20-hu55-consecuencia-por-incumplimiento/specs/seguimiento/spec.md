## ADDED Requirements

### Requirement: Bandeja de incumplimientos por decidir
El sistema MUST mostrar al Coordinador responsable del programa cada propuesta de consecuencia pendiente con el becario, el periodo, las condiciones incumplidas (esperado y obtenido), la consecuencia propuesta, el historial de llamados de atención y suspensiones anteriores y el reporte académico. MUST NOT mostrar los casos de becarios con los que el Coordinador tenga conflicto declarado. (RF-25, RN-02)

#### Scenario: Caso completo
- **GIVEN** una propuesta de suspensión pendiente
- **WHEN** el Coordinador abre la bandeja
- **THEN** ve el becario, el periodo, las condiciones, la consecuencia propuesta, el historial y el reporte

#### Scenario: Conflicto de interés
- **GIVEN** un Coordinador con conflicto declarado con un becario
- **WHEN** abre la bandeja
- **THEN** no ve el caso de ese becario y este se deriva al responsable alterno

### Requirement: Confirmar una suspensión
El sistema MUST permitir al Coordinador confirmar con justificación una propuesta de suspensión; MUST suspender la beca con tipo por incumplimiento, motivo precargado, acción esperada sugerida y fecha de revisión futura o marca indefinida, y MUST registrar ConsecuenciaConfirmada. La suspensión MUST ser posible solo desde una beca Activa o Renovada y MUST existir a lo sumo una suspensión vigente por beca. (HU-45, INV-BEC-03, INV-BEC-04, INV-SEG-08)

#### Scenario: CA-55.1 Confirmar suspensión
- **GIVEN** una propuesta de suspensión
- **WHEN** el Coordinador la confirma con justificación
- **THEN** la beca queda Suspendida con tipo por incumplimiento
- **AND** el Becario recibe el motivo y la acción esperada
- **AND** se registran BecaSuspendida y ConsecuenciaConfirmada

#### Scenario: Beca Renovada que se suspende
- **GIVEN** una propuesta de suspensión sobre una beca Renovada
- **WHEN** el Coordinador la confirma
- **THEN** la beca queda Suspendida y el historial conserva que fue renovada

#### Scenario: Suspensión ya vigente
- **GIVEN** una beca que ya tiene una suspensión vigente
- **WHEN** el Coordinador intenta confirmar otra suspensión
- **THEN** el sistema la rechaza y la propuesta no se confirma

### Requirement: Confirmar una revocación con código de un solo uso
Confirmar una revocación MUST exigir justificación y un código de un solo uso válido; con él, MUST dejar la beca Revocada con causa "incumplimiento grave" y MUST registrar ConsecuenciaConfirmada. La revocación MUST poder hacerse desde cualquier estado activo y MUST ser irreversible. Con un código inválido, vencido o agotado, la beca MUST NOT cambiar y la propuesta MUST seguir pendiente. (HU-48, RN-11, INV-BEC-06)

#### Scenario: CA-55.2 Confirmar revocación
- **GIVEN** una propuesta de revocación
- **WHEN** el Coordinador la confirma
- **THEN** se le pide el código de un solo uso
- **AND** con un código válido la beca queda Revocada y se registran BecaRevocada y ConsecuenciaConfirmada

#### Scenario: Código inválido
- **GIVEN** una propuesta de revocación
- **WHEN** el Coordinador ingresa un código incorrecto, vencido o agotado
- **THEN** la beca no cambia y la propuesta sigue pendiente
- **AND** el intento fallido queda registrado

#### Scenario: Revocación desde una beca Suspendida
- **GIVEN** una beca Suspendida con una suspensión vigente
- **WHEN** se confirma la revocación con código válido
- **THEN** la beca queda Revocada y la suspensión queda resuelta

#### Scenario: Beca revocada es final
- **GIVEN** una beca Revocada
- **WHEN** cualquier usuario intenta suspenderla, renovarla o reactivarla
- **THEN** el sistema lo rechaza y la beca no cambia

### Requirement: Ajustar la consecuencia
El sistema MUST permitir al Coordinador elegir una consecuencia distinta, más leve o más severa, dentro de las del programa, con justificación; MUST ejecutar la elegida (llamado de atención, suspensión o revocación con su código) y MUST registrar ConsecuenciaAjustada con la propuesta original y la elegida. (FA-1, INV-SEG-08, INV-SEG-09)

#### Scenario: CA-55.3 Ajuste
- **GIVEN** una propuesta de revocación
- **WHEN** el Coordinador la cambia por suspensión con justificación
- **THEN** la beca queda Suspendida
- **AND** la bitácora registra la consecuencia propuesta y la elegida

#### Scenario: Consecuencia ajena al programa
- **GIVEN** un programa sin la consecuencia de revocación configurada
- **WHEN** el Coordinador intenta ajustar a revocación
- **THEN** el sistema lo rechaza

### Requirement: Descartar la propuesta
El sistema MUST permitir al Coordinador descartar una propuesta con justificación, MUST registrar ConsecuenciaDescartada y MUST notificar al Becario, sin cambiar la beca. (FA-2)

#### Scenario: CA-55.4 Descarte
- **GIVEN** una propuesta pendiente
- **WHEN** el Coordinador la descarta con justificación
- **THEN** la beca no cambia y el Becario es notificado

### Requirement: Justificación obligatoria
Toda decisión sobre una propuesta MUST llevar justificación; sin ella MUST NOT registrarse ninguna decisión. (FA-3, CA-55.5, INV-SEG-08)

#### Scenario: CA-55.5 Sin justificación
- **GIVEN** una propuesta pendiente
- **WHEN** el Coordinador decide sin justificación
- **THEN** no se registra ninguna decisión y la propuesta sigue pendiente

### Requirement: La beca cambió antes de decidir
Si la beca se concluyó o se revocó antes de que se aplique la decisión, el sistema MUST cerrar la propuesta como no aplicable y MUST NOT modificar la beca. (FA-4)

#### Scenario: Beca revocada mientras tanto
- **GIVEN** una propuesta pendiente de una beca que ya fue revocada
- **WHEN** el Coordinador intenta confirmarla
- **THEN** la propuesta se cierra como no aplicable y la beca no cambia

### Requirement: Decisión y cambio de la beca en una sola operación
Confirmar o ajustar una consecuencia MUST registrar la decisión y el cambio de la beca como una sola operación: si el cambio de la beca no puede hacerse, la consecuencia MUST NOT quedar confirmada. Dos decisiones simultáneas sobre la misma beca MUST serializarse y la segunda MUST rechazarse si el estado ya cambió. (INV-BEC-01)

#### Scenario: Falla la suspensión
- **GIVEN** una propuesta de suspensión sobre una beca que ya no está Activa ni Renovada
- **WHEN** el Coordinador la confirma
- **THEN** la consecuencia no queda confirmada y la beca no cambia

#### Scenario: Decisiones simultáneas
- **GIVEN** dos Coordinadores que deciden la misma propuesta al mismo tiempo
- **WHEN** ambos envían su decisión
- **THEN** solo una se registra y la otra recibe el rechazo por conflicto

### Requirement: Efectos en otros servicios por eventos
Al suspender o revocar, el sistema MUST publicar los eventos con la información de negocio necesaria (causa o motivo, acción esperada, fecha de revisión, versión y hora del cambio) y MUST NOT modificar de forma síncrona pagos, presupuesto ni lista de espera. La consistencia con los pagos la cubren la consulta de estado y la conciliación del servicio de pagos. (Decisión 5)

#### Scenario: Revocación publicada
- **GIVEN** una beca que se revoca
- **WHEN** la operación se confirma
- **THEN** se publica BecaRevocada con la causa, el motivo, la versión y la hora
- **AND** los demás servicios reaccionan de forma asíncrona

### Requirement: Autorización del Coordinador
El sistema MUST permitir decidir solo al Coordinador responsable del programa con verificación en dos pasos y sin conflicto declarado con el becario, y MUST negar cualquier otro acceso sin modificar nada. (RD-23, RN-02)

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador sin asignación al programa del becario
- **WHEN** intenta decidir la propuesta
- **THEN** el sistema le niega el acceso

#### Scenario: Sin verificación en dos pasos
- **GIVEN** un Coordinador que inició sesión sin verificación en dos pasos
- **WHEN** intenta decidir una propuesta
- **THEN** el sistema le niega el acceso

### Requirement: Bitácora de la decisión
Cada decisión MUST quedar en la bitácora con el actor, la beca, la propuesta original, la elegida, la justificación, la fecha y la hora mediante ConsecuenciaConfirmada, ConsecuenciaAjustada o ConsecuenciaDescartada, guardada junto con el cambio. Los intentos de código fallidos MUST registrarse aunque la revocación se rechace. Los registros MUST NOT poder editarse ni eliminarse. Una falla al notificar MUST NOT revertir la decisión. (RN-03, INV-BEC-12)

#### Scenario: Registro en bitácora
- **GIVEN** una consecuencia confirmada
- **WHEN** se guarda
- **THEN** la bitácora contiene ConsecuenciaConfirmada con el Coordinador, la beca, la justificación, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** una decisión registrada
- **WHEN** falla el envío de la notificación al Becario
- **THEN** la decisión queda guardada y la notificación se reintenta
