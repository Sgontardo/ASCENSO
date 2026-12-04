## ADDED Requirements

### Requirement: Registro de un desembolso fallido
El sistema MUST permitir marcar Fallido un desembolso Programado cuya transferencia no llegó a salir, con motivo y fecha, sin modificar el desembolsado ni el comprometido, y MUST notificar al Becario. (RF-20, HU-44 FA-1)

#### Scenario: CA-44.2 Falla
- **GIVEN** un desembolso Programado de 300
- **WHEN** el Administrador financiero registra una falla con su motivo
- **THEN** el desembolso queda Fallido y el desembolsado no cambia
- **AND** se registra DesembolsoFallido y el Becario es notificado

#### Scenario: Falla de un desembolso que no está Programado
- **GIVEN** un desembolso Pagado
- **WHEN** el Administrador financiero intenta registrar una falla
- **THEN** el sistema lo rechaza

### Requirement: Registro de un desembolso devuelto
El sistema MUST permitir marcar Devuelto un desembolso Pagado, con fecha, monto devuelto (no mayor al pagado), motivo y referencia bancaria; MUST publicar DesembolsoDevuelto para que el programa traslade el monto de desembolsado a comprometido, y MUST notificar al Becario el motivo y pedirle verificar sus datos de pago. (RF-20, HU-44)

#### Scenario: CA-44.1 Devolución
- **GIVEN** un desembolso Pagado de 300
- **WHEN** el Administrador financiero registra su devolución
- **THEN** queda Devuelto
- **AND** se publica DesembolsoDevuelto para que el desembolsado baje 300 y el comprometido suba 300
- **AND** el Becario recibe el aviso con el motivo y la acción de verificar sus datos de pago

#### Scenario: FA-2 Devolución sin motivo
- **GIVEN** una devolución sin motivo
- **WHEN** el Administrador financiero confirma
- **THEN** el sistema exige el motivo y no registra nada

#### Scenario: Monto devuelto mayor al pagado
- **GIVEN** un desembolso Pagado de 300
- **WHEN** el Administrador financiero registra una devolución de 350
- **THEN** el sistema la rechaza

### Requirement: Reprogramación de un desembolso fallido o devuelto
El sistema MUST resolver cada desembolso Fallido o Devuelto con un desembolso nuevo Programado que lo referencia, validando el tope del periodo, y el original MUST conservarse como registro histórico. (RD-14, INV-CAL-08)

#### Scenario: CA-44.3 Reprogramación
- **GIVEN** un desembolso Devuelto de 300 con la beca Activa
- **WHEN** el Administrador financiero lo reprograma para el 2026-12-15
- **THEN** existe un desembolso Programado de 300 que referencia al original, y el original sigue Devuelto
- **AND** se registra DesembolsoReprogramado

#### Scenario: Reprogramación que supera el tope
- **GIVEN** un periodo cuyo tope ya está cubierto por otros desembolsos
- **WHEN** el Administrador financiero reprograma un Devuelto
- **THEN** el sistema rechaza la reprogramación e informa el máximo disponible

### Requirement: Sin volver atrás
Un desembolso Fallido o Devuelto MUST NOT volver a Programado ni pasar a Pagado. (RD-14)

#### Scenario: CA-44.4 Sin volver atrás
- **GIVEN** un desembolso Fallido
- **WHEN** se intenta cambiarlo a Programado o a Pagado
- **THEN** el sistema lo rechaza

### Requirement: Reprogramación según el estado de la beca
Al reprogramar, el desembolso nuevo MUST quedar Programado si la beca está Activa o Renovada y Detenido si está Suspendida; si la beca está Revocada o Concluida, el sistema MUST NOT reprogramar, MUST cancelar el pendiente y MUST publicar DesembolsoCancelado para que el programa libere el monto. (HU-44 FA-3, FA-4)

#### Scenario: FA-3 Beca suspendida
- **GIVEN** un desembolso Devuelto de una beca Suspendida
- **WHEN** el Administrador financiero lo reprograma
- **THEN** el desembolso nuevo queda Detenido y se programará si la beca se reactiva

#### Scenario: CA-44.5 Beca revocada
- **GIVEN** un desembolso Devuelto de una beca Revocada
- **WHEN** se resuelve
- **THEN** se cancela y se publica DesembolsoCancelado para que el monto vuelva al disponible del programa

### Requirement: Desembolsos por resolver
El sistema MUST mostrar en la bandeja "Desembolsos por resolver" los Fallidos y Devueltos sin reprogramación ni cancelación, y MUST NOT contarlos como pagados en ningún reporte. (HU-44 FA-5)

#### Scenario: CA-44.6 No cuenta como pagado
- **GIVEN** un desembolso Fallido sin resolver
- **WHEN** se consulta el reporte financiero
- **THEN** no suma en desembolsado

#### Scenario: Bandeja
- **GIVEN** un Fallido y un Devuelto sin resolver y un Devuelto ya reprogramado
- **WHEN** el Administrador financiero abre "Desembolsos por resolver"
- **THEN** ve solo los dos sin resolver

### Requirement: Bitácora y acceso
Cada falla, devolución, reprogramación y cancelación MUST quedar en la bitácora con el actor, el desembolso, la fecha y la hora, junto con el cambio; y solo el Administrador financiero con verificación en dos pasos MUST poder registrarlas. (RN-03, RN-12)

#### Scenario: Registro en bitácora
- **GIVEN** una devolución registrada
- **WHEN** se guarda
- **THEN** la bitácora contiene DesembolsoDevuelto con el actor, el desembolso, el monto, la fecha y la hora

#### Scenario: Rol o sesión sin permiso
- **GIVEN** un Coordinador o un Administrador financiero sin verificación en dos pasos
- **WHEN** intenta registrar una falla
- **THEN** se le niega el acceso y el desembolso no cambia