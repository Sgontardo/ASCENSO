## ADDED Requirements

### Requirement: Programación del calendario según la modalidad
El sistema MUST permitir al Administrador financiero programar los desembolsos de un becario activo para el periodo, MUST proponer el calendario según la modalidad elegida (Mensual: cuotas iguales, una por mes del periodo; Por semestre: un pago al inicio del periodo; Pago directo a la universidad: un pago a la universidad aliada al inicio del periodo) y MUST registrar cada desembolso en estado Programado con fecha, monto y destinatario. (RF-19, HU-42)

#### Scenario: CA-42.1 Mensual
- **GIVEN** una beca Activa con monto aprobado de 1.200 en un periodo de 4 meses
- **WHEN** el Administrador financiero elige la modalidad Mensual
- **THEN** el sistema propone 4 desembolsos de 300 al Becario

#### Scenario: CA-42.2 Pago directo
- **GIVEN** la modalidad Pago directo a la universidad
- **WHEN** el Administrador financiero programa
- **THEN** el destinatario de cada desembolso es la universidad aliada del Becario

#### Scenario: Por semestre
- **GIVEN** una beca Activa con monto aprobado de 1.200
- **WHEN** el Administrador financiero elige Por semestre
- **THEN** el sistema propone un desembolso de 1.200 al inicio del periodo

#### Scenario: Cuotas que no dividen exacto
- **GIVEN** un monto aprobado de 1.000 en un periodo de 3 meses
- **WHEN** el Administrador financiero elige Mensual
- **THEN** las 3 cuotas suman exactamente 1.000 (la diferencia de redondeo se absorbe en la última)

#### Scenario: Ajuste y confirmación
- **GIVEN** un calendario propuesto
- **WHEN** el Administrador financiero ajusta una fecha y confirma
- **THEN** el sistema registra cada desembolso como Programado y se registra CalendarioDeDesembolsosProgramado

### Requirement: Tope por becario y periodo
El sistema MUST rechazar un calendario cuya suma supere el monto aprobado del periodo, e informar el monto máximo disponible; MUST rechazar fechas fuera del periodo académico y montos menores o iguales a cero. Programar MUST NOT consumir presupuesto nuevo del programa. (RN-18, HU-42 FA-4, FA-5)

#### Scenario: CA-42.3 Tope
- **GIVEN** un monto aprobado de 1.200
- **WHEN** se confirma un calendario que suma 1.300
- **THEN** el sistema lo rechaza e informa el máximo 1.200

#### Scenario: FA-5 Fecha fuera del periodo
- **GIVEN** un desembolso con fecha fuera del periodo académico
- **WHEN** el Administrador financiero confirma
- **THEN** el sistema señala el desembolso y no registra el calendario

#### Scenario: Monto no positivo
- **GIVEN** un desembolso con monto 0
- **WHEN** el Administrador financiero confirma
- **THEN** el sistema lo rechaza

#### Scenario: El programa no consume presupuesto
- **GIVEN** un calendario válido
- **WHEN** se registra
- **THEN** no se publica ningún evento que modifique el presupuesto comprometido del programa

### Requirement: Agregar desembolsos a un calendario existente
Si la beca ya tiene desembolsos en el periodo, el sistema MUST permitir agregar otros mientras la suma de Programados, Detenidos y Pagados no supere el monto aprobado. (HU-42 FA-6)

#### Scenario: CA-42.6 Agregar sin exceder
- **GIVEN** 900 ya programados de un monto aprobado de 1.200
- **WHEN** el Administrador financiero agrega un desembolso de 400
- **THEN** el sistema lo rechaza

#### Scenario: Agregar dentro del tope
- **GIVEN** 900 ya programados de un monto aprobado de 1.200
- **WHEN** el Administrador financiero agrega un desembolso de 300
- **THEN** el desembolso queda Programado en el mismo calendario

### Requirement: Solo becas Activas o Renovadas
El sistema MUST permitir programar desembolsos únicamente para becas Activas o Renovadas y MUST informar el estado cuando la beca esté en otro. (RF-19, HU-42 FA-1)

#### Scenario: CA-42.5 Solo activas
- **GIVEN** una beca Suspendida
- **WHEN** el Administrador financiero intenta programar
- **THEN** el sistema lo rechaza e informa que solo se programan becas Activas o Renovadas

#### Scenario: Bandeja de becas por programar
- **GIVEN** becas Activas, Renovadas y Suspendidas, algunas con calendario en el periodo
- **WHEN** el Administrador financiero abre "Becas por programar"
- **THEN** ve solo las Activas o Renovadas sin calendario, con el becario, el programa, el monto aprobado del periodo y si tienen datos de pago registrados

### Requirement: Compromiso aprobado cuando el programa lo exige
Si el programa exige compromiso firmado, el sistema MUST permitir programar solo cuando está Aprobado e MUST indicar su estado en caso contrario. (RN-17, HU-42 FA-2)

#### Scenario: CA-42.4 Compromiso pendiente
- **GIVEN** una beca de un programa con compromiso en estado En revisión
- **WHEN** el Administrador financiero intenta programar
- **THEN** el sistema lo rechaza e indica el estado del compromiso

### Requirement: Datos de pago del destinatario
Si la modalidad paga al becario y este no tiene datos de pago registrados, el sistema MUST NOT permitir programar con esa modalidad y MUST notificar al Becario que debe registrarlos. (HU-42 FA-3)

#### Scenario: FA-3 Sin datos de pago
- **GIVEN** una modalidad que paga al Becario y un Becario sin datos de pago
- **WHEN** el Administrador financiero intenta programar
- **THEN** el sistema no lo permite
- **AND** el Becario recibe la notificación de que debe registrar sus datos de pago

#### Scenario: Pago directo no exige datos del becario
- **GIVEN** la modalidad Pago directo a la universidad y un Becario sin datos de pago
- **WHEN** el Administrador financiero programa
- **THEN** el calendario se registra

### Requirement: Aviso de pago directo al registrar datos de pago
Cuando todos los desembolsos de la beca van a la universidad aliada, al intentar registrar datos de pago el sistema MUST informar al Becario que no necesita registrar datos propios. (HU-40 FA-4)

#### Scenario: FA-4 Pago directo a la universidad
- **GIVEN** un Becario cuyos desembolsos van todos a la universidad aliada
- **WHEN** intenta registrar datos de pago
- **THEN** el sistema le informa que no necesita registrarlos

### Requirement: Notificación del calendario y bitácora
El sistema MUST notificar al Becario su calendario (fechas, montos y destinatario) solo si quedó guardado, y MUST registrar en la bitácora CalendarioDeDesembolsosProgramado y DesembolsoProgramado con el actor, la beca, la fecha y la hora, junto con el cambio. Una falla al notificar MUST NOT revertirlo. (RN-03, HU-42)

#### Scenario: Notificación al Becario
- **GIVEN** un calendario programado
- **WHEN** queda guardado
- **THEN** el Becario recibe su calendario con las fechas, los montos y el destinatario

#### Scenario: Calendario rechazado no deja rastro
- **GIVEN** un calendario que supera el tope
- **WHEN** el sistema lo rechaza
- **THEN** no hay fila de bitácora ni notificación

### Requirement: Acceso del Administrador financiero
Solo el Administrador financiero, con sesión con verificación en dos pasos, MUST poder programar desembolsos; el servidor MUST verificarlo en cada operación a partir del token y MUST negar el acceso en cualquier otro caso. (RN-12, HU-42)

#### Scenario: Rol o sesión sin permiso
- **GIVEN** un Becario, un Coordinador, o un Administrador financiero sin verificación en dos pasos
- **WHEN** intenta programar un calendario
- **THEN** se le niega el acceso y no se registra nada