## ADDED Requirements

### Requirement: Registro de donantes con identificación fiscal única
El Administrador financiero o la Dirección MUST poder registrar un donante con nombre o razón social (2 a 150 caracteres), tipo (empresa, egresado o persona), identificación fiscal y contacto (persona, correo y teléfono). La identificación MUST tener el formato de su tipo (RIF para empresa; cédula o RIF personal para persona y egresado) y MUST ser única entre donantes, comparada sin guiones, sin espacios y sin distinguir mayúsculas. El donante MUST nacer Activo y se MUST registrar `DonanteRegistrado`. Ante una identificación duplicada, el sistema MUST rechazar el registro y SHOULD indicar el donante existente para abrirlo. (RF-13, CA-29.1, FA-1)

#### Scenario: Registrar un donante válido
- **GIVEN** el Administrador financiero con verificación en dos pasos
- **WHEN** registra un donante empresa con nombre, RIF J-12345678-9 y contacto válido
- **THEN** el donante queda Activo
- **AND** se registra `DonanteRegistrado`

#### Scenario: CA-29.1 Identificación duplicada
- **GIVEN** un donante con RIF J-12345678-9
- **WHEN** se registra otro donante con el mismo RIF
- **THEN** el sistema lo rechaza e indica el donante existente

#### Scenario: Duplicado escrito de otra forma
- **GIVEN** un donante con RIF J-12345678-9
- **WHEN** se registra otro con "j123456789"
- **THEN** el sistema lo rechaza como duplicado

#### Scenario: Formato de identificación inválido
- **WHEN** se registra un donante empresa con la identificación "ABC-123"
- **THEN** el sistema lo rechaza y señala el campo

#### Scenario: Campos obligatorios del donante
- **WHEN** se registra un donante sin nombre, sin identificación o sin correo de contacto
- **THEN** el sistema lo rechaza y señala cada campo faltante

#### Scenario: Altas simultáneas con la misma identificación
- **GIVEN** dos solicitudes simultáneas que registran un donante con el mismo RIF
- **WHEN** ambas llegan al mismo tiempo
- **THEN** solo una prospera y la otra recibe el rechazo por identificación duplicada

### Requirement: Contacto y desactivación del donante
El sistema MUST permitir actualizar la persona, el correo y el teléfono de contacto de un donante, registrando `DonanteActualizado` con el contacto anterior y el nuevo, y MUST NOT permitir cambiar su identificación fiscal. El sistema MUST permitir desactivar un donante Activo: pasa a Inactivo, se registra `DonanteDesactivado`, conserva todos sus aportes y MUST NOT recibir aportes nuevos ni ofrecerse al registrar un programa. (FA-5, FA-6)

#### Scenario: FA-6 Actualizar el contacto
- **GIVEN** un donante registrado
- **WHEN** el Administrador cambia la persona, el correo y el teléfono de contacto
- **THEN** los datos se actualizan
- **AND** se registra `DonanteActualizado`

#### Scenario: FA-6 La identificación no cambia
- **WHEN** se intenta cambiar la identificación fiscal de un donante
- **THEN** el sistema no lo permite

#### Scenario: FA-5 Desactivar un donante
- **GIVEN** un donante Activo con aportes registrados
- **WHEN** el Administrador lo desactiva
- **THEN** el donante pasa a Inactivo
- **AND** sus aportes anteriores se conservan

#### Scenario: FA-5 Donante Inactivo no recibe aportes
- **GIVEN** un donante Inactivo
- **WHEN** se le intenta registrar un aporte o se lo agrega al registrar un programa (HU-26)
- **THEN** el sistema lo rechaza

### Requirement: Registro de aportes por programa y periodo
El sistema MUST registrar cada aporte como un movimiento asociado a un donante Activo y registrado, a un programa existente y a un periodo académico existente, con monto mayor que cero (dos decimales), fecha del aporte (no futura) y referencia del acuerdo (1 a 200 caracteres). Al registrarlo MUST recalcular el presupuesto total y el disponible del programa y registrar `AporteRegistrado`. El alta del donante y el alta del aporte MUST ser operaciones independientes. (RF-13, CA-29.2, FA-2, FA-3)

#### Scenario: CA-29.2 El aporte suma al presupuesto
- **GIVEN** un programa con presupuesto total 50.000 y un donante Activo
- **WHEN** el Administrador registra un aporte de 10.000 con periodo, fecha y referencia del acuerdo
- **THEN** el presupuesto total pasa a 60.000
- **AND** se registra `AporteRegistrado`

#### Scenario: FA-2 Aporte a un donante existente
- **GIVEN** un donante Activo ya registrado
- **WHEN** el Administrador registra un aporte para él
- **THEN** el aporte se registra sin volver a registrar al donante

#### Scenario: FA-3 Monto cero o negativo
- **WHEN** se registra un aporte con monto 0 o negativo
- **THEN** el sistema no lo registra

#### Scenario: Programa o periodo inexistente
- **WHEN** se registra un aporte a un programa o a un periodo académico que no existe
- **THEN** el sistema no lo registra e indica cuál no existe

#### Scenario: Fecha futura o datos faltantes
- **WHEN** se registra un aporte con fecha futura, sin fecha o sin referencia del acuerdo
- **THEN** el sistema no lo registra y señala cada campo

#### Scenario: El donante permanece aunque su primer aporte falle
- **GIVEN** un donante recién registrado
- **WHEN** el registro de su primer aporte falla por un dato inválido
- **THEN** el donante sigue registrado y Activo

### Requirement: Aportes inmutables y corrección con ajustes
Un aporte registrado MUST NOT poder editarse ni borrarse por ninguna vía (dominio, API ni persistencia) (RD-10). Un aporte MUST corregirse solo con un ajuste: un registro nuevo, de monto positivo o negativo distinto de cero, con justificación obligatoria (5 a 1.000 caracteres) y referencia a un aporte existente del mismo programa. El ajuste MUST recalcular el presupuesto total y registrar `AporteAjustado` con la justificación. El sistema MUST rechazar un ajuste que deje el disponible del programa por debajo de cero o que deje negativo el neto del aporte corregido. (FA-4, CA-29.4, CA-29.5)

#### Scenario: CA-29.4 Aporte inmutable
- **GIVEN** un aporte registrado
- **WHEN** alguien intenta editar su monto o borrarlo
- **THEN** se rechaza y el aporte conserva su valor original

#### Scenario: FA-4 Ajuste negativo
- **GIVEN** un aporte de 10.000 en un programa con disponible suficiente
- **WHEN** el Administrador registra un ajuste de -2.000 con justificación que referencia ese aporte
- **THEN** se crea un ajuste nuevo y el aporte original no cambia
- **AND** el presupuesto total baja 2.000
- **AND** se registra `AporteAjustado` con la justificación

#### Scenario: Ajuste positivo
- **GIVEN** un aporte de 10.000 registrado por un monto menor al acordado
- **WHEN** el Administrador registra un ajuste de +500 con justificación
- **THEN** el presupuesto total sube 500

#### Scenario: Ajuste sin justificación, de monto cero o sin aporte original
- **WHEN** se registra un ajuste sin justificación, de monto 0 o que no referencia un aporte del programa
- **THEN** el sistema lo rechaza

#### Scenario: CA-29.5 Ajuste que dejaría el disponible negativo
- **GIVEN** un programa con disponible 5.000
- **WHEN** se registra un ajuste de -8.000
- **THEN** el sistema lo rechaza y el presupuesto total no cambia

#### Scenario: Ajuste que deja el disponible exactamente en cero
- **GIVEN** un programa con disponible 5.000 cuyo único aporte es de 5.000
- **WHEN** se registra un ajuste de -5.000
- **THEN** el sistema lo acepta y el disponible queda en 0

#### Scenario: Ajuste que dejaría negativo el neto del aporte
- **GIVEN** un programa con aportes de 10.000 y de 2.000
- **WHEN** se registra un ajuste de -3.000 sobre el aporte de 2.000
- **THEN** el sistema lo rechaza

#### Scenario: Operaciones simultáneas sobre el mismo programa
- **GIVEN** un programa con disponible 1.500
- **WHEN** se registran al mismo tiempo dos ajustes de -1.000
- **THEN** solo uno prospera y el disponible nunca queda por debajo de cero

### Requirement: Consultas de aportes
El sistema MUST permitir consultar los aportes por donante, por programa y por periodo académico, cada uno con su donante, programa, periodo, monto, fecha, referencia, sus ajustes y su monto neto. El sistema MUST permitir buscar donantes por nombre o identificación y ver su detalle. (CA-29.3)

#### Scenario: CA-29.3 Varios programas y varios donantes
- **GIVEN** un donante con aportes a dos programas y un programa con aportes de tres donantes
- **WHEN** se consultan los aportes por donante, por programa y por periodo
- **THEN** cada consulta devuelve los aportes de ese criterio
- **AND** los ajustes aparecen junto al aporte que corrigen

### Requirement: Acceso solo para Finanzas o Dirección con verificación en dos pasos
Registrar, actualizar, desactivar y consultar donantes, aportes y ajustes MUST estar permitido solo al Administrador financiero o a la Dirección con verificación en dos pasos (RN-12). Un Coordinador de programa MUST recibir acceso denegado. (CA-29.6)

#### Scenario: CA-29.6 El Coordinador no registra
- **GIVEN** un Coordinador de programa
- **WHEN** intenta registrar un donante o un aporte
- **THEN** se le niega el acceso

#### Scenario: La Dirección también registra
- **GIVEN** un usuario de Dirección con verificación en dos pasos
- **WHEN** registra un donante y un aporte
- **THEN** ambas operaciones se aceptan

#### Scenario: RN-12 Sin verificación en dos pasos
- **GIVEN** un Administrador financiero sin verificación en dos pasos
- **WHEN** intenta registrar un donante o un aporte
- **THEN** se le niega el acceso

### Requirement: Bitácora sin notificaciones
Cada alta de donante, actualización de contacto, desactivación, aporte y ajuste MUST registrarse en la bitácora con evento, actor, tipo de usuario, fecha y hora UTC, agregado, justificación y datos, en la misma transacción que el cambio (RN-03). La bitácora MUST identificar al donante por su id y MUST NOT guardar su identificación fiscal, correo ni teléfono completos. Estas operaciones MUST NOT enviar notificaciones.

#### Scenario: RN-03 Todo o nada
- **GIVEN** un aporte o un ajuste válido
- **WHEN** falla la escritura de la bitácora
- **THEN** no se registra el aporte ni el ajuste

#### Scenario: Datos personales fuera de la bitácora
- **GIVEN** un donante registrado
- **WHEN** se consulta su entrada de bitácora
- **THEN** su entrada de bitácora tiene su id y su tipo, pero no su identificación, correo ni teléfono completos

#### Scenario: Sin notificaciones
- **GIVEN** un donante Activo y un programa
- **WHEN** se registra un aporte o un ajuste
- **THEN** el sistema no envía ninguna notificación
