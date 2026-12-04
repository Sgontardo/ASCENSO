## ADDED Requirements

### Requirement: Consulta del calendario y estado de los desembolsos
El sistema MUST mostrar al Becario, por periodo, cada desembolso de su beca con fecha, monto, destinatario y estado, el total pagado frente al monto aprobado y el pendiente; si el desembolso está Pagado, MUST mostrar la fecha de pago y la referencia. (RF-19, RF-20, HU-49)

#### Scenario: CA-49.1 Calendario
- **GIVEN** una beca con monto aprobado de 1.200, un desembolso Pagado de 300 y tres Programados de 300
- **WHEN** el Becario consulta
- **THEN** ve pagado 300, pendiente 900 y los cuatro desembolsos con su estado

#### Scenario: Desembolso Pagado
- **GIVEN** un desembolso Pagado con fecha de pago y referencia
- **WHEN** el Becario consulta
- **THEN** ve la fecha de pago y la referencia de ese desembolso

#### Scenario: Destinatario
- **GIVEN** desembolsos al Becario y desembolsos a la universidad aliada
- **WHEN** el Becario consulta
- **THEN** ve "yo" o "mi universidad" como destinatario de cada uno

#### Scenario: Otro periodo
- **GIVEN** un Becario con calendarios en dos periodos
- **WHEN** elige el periodo anterior
- **THEN** ve el historial de ese periodo

### Requirement: Pagos fallidos o devueltos con la acción esperada
Cuando un desembolso está Fallido o Devuelto, el sistema MUST resaltarlo y MUST mostrar el motivo y la acción esperada del Becario. (HU-49 FA-2)

#### Scenario: CA-49.2 Devuelto con acción
- **GIVEN** un desembolso Devuelto por cuenta inexistente
- **WHEN** el Becario consulta
- **THEN** ve el motivo y la acción de verificar sus datos de pago

### Requirement: Beca suspendida
Si la beca está Suspendida, el sistema MUST mostrar los desembolsos Detenidos, el motivo y lo que el Becario debe resolver. (HU-49 FA-3)

#### Scenario: CA-49.3 Suspendida
- **GIVEN** una beca Suspendida con desembolsos Detenidos
- **WHEN** el Becario consulta
- **THEN** ve sus desembolsos Detenidos, el motivo de la suspensión y lo que debe resolver

### Requirement: Sin calendario
Si la beca aún no tiene desembolsos programados, el sistema MUST informarlo y, si faltan los datos de pago o el compromiso aprobado, MUST indicar la acción correspondiente. (HU-49 FA-1)

#### Scenario: FA-1 Sin calendario
- **GIVEN** una beca sin desembolsos programados y un Becario sin datos de pago
- **WHEN** el Becario consulta
- **THEN** el sistema informa que los desembolsos aún no se han programado e indica que debe registrar sus datos de pago

### Requirement: Solo lo propio
El sistema MUST mostrar al Becario solo los desembolsos de su propia beca, a partir de la identidad del token de la sesión, y MUST negar el acceso en cualquier otro caso. (HU-49 FA-4, RNF de confidencialidad)

#### Scenario: CA-49.4 Solo lo propio
- **GIVEN** un Becario autenticado
- **WHEN** solicita los desembolsos de otra beca
- **THEN** el sistema le niega el acceso

#### Scenario: Sin sesión
- **GIVEN** una solicitud sin token
- **WHEN** se consulta el calendario
- **THEN** el sistema responde que la autenticación es requerida