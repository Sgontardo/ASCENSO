## ADDED Requirements

### Requirement: Línea de tiempo cronológica de la beca
El sistema MUST mostrar para cada beca una línea de tiempo en orden cronológico, del más antiguo al más reciente, con su otorgamiento, la carta y el compromiso, cada desembolso, cada reporte académico y su evaluación, cada renovación, suspensión, pausa y reactivación y su conclusión o revocación, construida a partir de la bitácora. Cada evento MUST mostrar fecha y hora, qué ocurrió y, si aplica, el documento asociado. (RF-28, RN-03)

#### Scenario: CA-61.1 Orden cronológico
- **GIVEN** una beca otorgada en 2026-1, con dos desembolsos, un reporte académico y una renovación a 2026-2
- **WHEN** el Becario consulta
- **THEN** ve esos eventos en orden de fecha

#### Scenario: CA-61.2 Completa
- **GIVEN** una beca con una suspensión y su reactivación
- **WHEN** se consulta la línea de tiempo
- **THEN** ambas aparecen con su motivo y su fecha

#### Scenario: Documento asociado
- **GIVEN** un reporte con constancias
- **WHEN** el Becario abre el detalle del evento
- **THEN** ve el documento asociado

### Requirement: Filtros y detalle de un evento
El Becario MUST poder filtrar la línea de tiempo por tipo de evento o por periodo y abrir el detalle de un evento. (HU-61 paso 4)

#### Scenario: Filtro por periodo
- **GIVEN** una línea de tiempo con eventos de 2026-1 y 2026-2
- **WHEN** el Becario filtra por 2026-2
- **THEN** solo ve los eventos de ese periodo

### Requirement: Detalle según el rol
El sistema MUST mostrar a cada rol solo los detalles que le corresponden: el Becario MUST ver el motivo y la acción esperada de una suspensión; el Coordinador, el Administrador financiero y la Dirección MUST ver además quién tomó la decisión y su justificación. La línea de tiempo MUST NOT mostrar al Becario la justificación interna ni a ningún rol el número de cuenta completo. (RNF de confidencialidad, FA-1)

#### Scenario: CA-61.3 Detalle por rol
- **GIVEN** una suspensión
- **WHEN** la consulta el Becario
- **THEN** ve el motivo y la acción esperada
- **AND** cuando la consulta el Coordinador ve además quién la decidió y su justificación

#### Scenario: Sin datos sensibles
- **GIVEN** una beca con datos de pago registrados
- **WHEN** cualquier rol consulta su línea de tiempo
- **THEN** no aparece el número de cuenta completo

### Requirement: Acceso solo a lo propio o a lo asignado
El sistema MUST permitir al Becario ver únicamente la línea de tiempo de su beca, y a la Fundación solo la de becas de los programas a los que tiene acceso, y MUST negar cualquier otro acceso sin modificar nada ni revelar información de la beca. (CA-61.4, FA-4, RD-23)

#### Scenario: CA-61.4 Solo lo propio
- **GIVEN** un Becario autenticado
- **WHEN** solicita la línea de tiempo de otra beca
- **THEN** el sistema le niega el acceso

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador sin asignación al programa de la beca
- **WHEN** solicita su línea de tiempo
- **THEN** el sistema le niega el acceso

### Requirement: Varias becas y beca recién otorgada
Si la persona tuvo varias becas, el sistema MUST listarlas y dejar elegir una. Si una beca solo tiene eventos de otorgamiento, MUST mostrarlos e indicar el próximo paso esperado (compromiso o datos de pago). (FA-2, FA-3)

#### Scenario: Varias becas
- **GIVEN** un Becario con dos becas
- **WHEN** abre su historial
- **THEN** el sistema las lista y le deja elegir una

#### Scenario: Beca recién otorgada
- **GIVEN** una beca Otorgada de un programa que exige compromiso
- **WHEN** el Becario consulta
- **THEN** ve el otorgamiento y el próximo paso "entregar el compromiso"

### Requirement: Consulta sin efectos
La consulta de la línea de tiempo MUST ser de solo lectura: MUST NOT generar eventos, registros de bitácora ni notificaciones. Si parte de los hitos de otros servicios no está disponible, el sistema MUST mostrar los disponibles e indicar que la vista es parcial. (RN-03)

#### Scenario: Consulta sin cambios
- **GIVEN** una beca con línea de tiempo
- **WHEN** se consulta varias veces
- **THEN** no se crean registros ni eventos

#### Scenario: Hitos de otro servicio no disponibles
- **GIVEN** que los hitos de desembolsos no pueden obtenerse en ese momento
- **WHEN** el Becario consulta
- **THEN** ve los hitos disponibles y el aviso de que la vista es parcial
