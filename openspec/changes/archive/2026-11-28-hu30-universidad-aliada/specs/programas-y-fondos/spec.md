## ADDED Requirements

### Requirement: Registro de una universidad aliada con su convenio
La Dirección MUST poder registrar una universidad aliada con nombre, identificación legal (RIF) única, un convenio con resumen, documento PDF y fechas de inicio y de fin, al menos una carrera con costo de matrícula de referencia mayor que cero para un periodo académico existente, un contacto designado y los datos bancarios para el pago directo. El convenio MUST nacer Vigente. El sistema MUST NOT registrar la universidad si alguno de esos datos falta o es inválido. (HU-30 pasos 1–7, CA-30.1)

#### Scenario: CA-30.1 Registro válido
- **GIVEN** un convenio del 2026-01-01 al 2028-12-31 con dos carreras de costo 1.200 en el periodo 2026-2
- **WHEN** la Dirección guarda la universidad
- **THEN** la universidad queda registrada con su convenio Vigente, sus dos carreras y sus dos costos

#### Scenario: CA-30.3 Sin carreras
- **GIVEN** un convenio sin carreras
- **WHEN** la Dirección guarda
- **THEN** el sistema rechaza el registro e indica que se requiere al menos una carrera

#### Scenario: FA-2 Fechas inválidas
- **GIVEN** un convenio cuya fecha de fin es anterior o igual a la de inicio
- **WHEN** la Dirección guarda
- **THEN** el sistema rechaza el registro y señala las fechas

#### Scenario: FA-2 Costo inválido
- **GIVEN** una carrera con costo de matrícula 0 o negativo
- **WHEN** la Dirección guarda
- **THEN** el sistema rechaza el registro y señala el costo

#### Scenario: Convenio ya vencido
- **GIVEN** un convenio cuya fecha de fin ya pasó
- **WHEN** la Dirección guarda
- **THEN** el sistema rechaza el registro

#### Scenario: Periodo académico inexistente
- **GIVEN** un costo asociado a un periodo académico que no existe
- **WHEN** la Dirección guarda
- **THEN** el sistema rechaza el registro

#### Scenario: Integración académica con credenciales
- **GIVEN** una URL de API académica que incluye usuario y contraseña
- **WHEN** la Dirección guarda
- **THEN** el sistema rechaza el registro y no guarda la URL

### Requirement: Identificación legal única
El sistema MUST NOT registrar dos universidades con la misma identificación legal, aunque se escriba de otra forma, y MUST ofrecer abrir la existente. (CA-30.2, FA-1)

#### Scenario: CA-30.2 RIF repetido
- **GIVEN** una universidad registrada con RIF J-00012345-0
- **WHEN** la Dirección registra otra con RIF j000123450
- **THEN** el sistema rechaza el registro e informa el identificador de la universidad existente

#### Scenario: Registros simultáneos con el mismo RIF
- **GIVEN** dos registros simultáneos con el mismo RIF
- **WHEN** ambos se guardan
- **THEN** solo uno queda registrado y el otro recibe el rechazo por identificación duplicada

### Requirement: Documento del convenio en el almacén de archivos
El documento del convenio MUST ser un PDF y MUST quedar guardado en el servicio de archivos de la Fundación, asociado a la universidad. Si el registro falla después de guardar el documento, el sistema MUST borrarlo. (CA-30.5, RN-13)

#### Scenario: CA-30.5 Documento guardado
- **GIVEN** el PDF del convenio
- **WHEN** la Dirección guarda la universidad
- **THEN** el documento queda almacenado y la universidad guarda su referencia, tipo y tamaño

#### Scenario: Archivo que no es PDF
- **GIVEN** un archivo que no empieza con la firma de un PDF
- **WHEN** la Dirección guarda
- **THEN** el sistema rechaza el registro y no guarda el archivo

#### Scenario: Registro fallido después de guardar el documento
- **GIVEN** un registro cuyo RIF resulta duplicado al guardar
- **WHEN** el registro se rechaza
- **THEN** el documento guardado se borra

### Requirement: Renovación del convenio y carreras
La Dirección MUST poder renovar el convenio con nuevas fechas y documento; el anterior MUST conservarse en el historial y MUST haber un solo convenio Vigente. Agregar una carrera MUST exigir su costo de referencia. Retirar una carrera MUST impedir que se ofrezca para nuevas postulaciones y programas, sin afectar becas vigentes. (FA-3, FA-4)

#### Scenario: FA-3 Renovar un convenio vencido
- **GIVEN** una universidad con su convenio Vencido
- **WHEN** la Dirección registra un convenio nuevo del 2027-01-01 al 2029-12-31
- **THEN** el convenio nuevo queda Vigente, el anterior queda en el historial y la universidad vuelve a estar disponible

#### Scenario: Renovar con un convenio todavía Vigente
- **GIVEN** una universidad con su convenio Vigente
- **WHEN** la Dirección registra un convenio nuevo
- **THEN** el convenio anterior pasa a Vencido y queda un solo convenio Vigente

#### Scenario: FA-4 Agregar una carrera con su costo
- **GIVEN** una universidad con convenio Vigente
- **WHEN** la Dirección agrega la carrera Ingeniería Civil con costo 1.500 en 2026-2
- **THEN** la carrera queda activa con su costo

#### Scenario: FA-4 Agregar una carrera sin costo
- **GIVEN** una universidad con convenio Vigente
- **WHEN** la Dirección agrega una carrera sin costo de referencia
- **THEN** el sistema la rechaza

#### Scenario: FA-4 Retirar una carrera
- **GIVEN** una universidad con dos carreras activas
- **WHEN** la Dirección retira una
- **THEN** esa carrera deja de ofrecerse a postulantes y programas, y las demás siguen disponibles

#### Scenario: Retirar la última carrera activa
- **GIVEN** una universidad con una sola carrera activa
- **WHEN** la Dirección intenta retirarla
- **THEN** el sistema lo rechaza porque el convenio quedaría sin carreras

### Requirement: Vencimiento del convenio
Al pasar la fecha de fin, el sistema MUST cambiar el convenio a Vencido, MUST dejar de ofrecer la universidad para nuevos perfiles, programas y postulaciones, y MUST publicar `ConvenioVencido` con los programas que usan la universidad para notificar a la Dirección y a sus Coordinadores. Las becas vigentes MUST NOT cambiar de estado. (HU-30 paso 8, CA-30.4, FA-5)

#### Scenario: CA-30.4 Vencimiento
- **GIVEN** un convenio con fin 2026-12-31
- **WHEN** llega el 2027-01-01 y corre el proceso de vencimiento
- **THEN** el convenio queda Vencido y la universidad no aparece al consultar las universidades con convenio vigente

#### Scenario: La universidad deja de ofrecerse aunque el proceso no haya corrido
- **GIVEN** un convenio con fin 2026-12-31 todavía en estado Vigente
- **WHEN** se consultan las universidades disponibles el 2027-01-01
- **THEN** la universidad no aparece

#### Scenario: Aviso a los programas que la usan
- **GIVEN** dos programas cuya configuración incluye la universidad
- **WHEN** su convenio vence
- **THEN** `ConvenioVencido` incluye los identificadores de esos dos programas

#### Scenario: Proceso idempotente
- **GIVEN** un convenio ya Vencido
- **WHEN** el proceso de vencimiento vuelve a correr
- **THEN** no se registra un nuevo `ConvenioVencido`

### Requirement: Datos bancarios con código de un solo uso
Cambiar los datos bancarios de la universidad MUST exigir un código de un solo uso emitido para esos datos exactos. Los datos bancarios MUST guardarse cifrados y MUST NOT mostrarse completos en respuestas, eventos ni bitácora: solo los últimos 4 dígitos de la cuenta. (Nota de la HU-30, RN-11)

#### Scenario: Cambio con código válido
- **GIVEN** la Dirección pidió el código para una cuenta nueva
- **WHEN** confirma el cambio con el código correcto dentro de su vigencia
- **THEN** los datos bancarios cambian y se registra `DatosBancariosDeLaUniversidadCambiados` con la cuenta enmascarada

#### Scenario: Código incorrecto, vencido o ya usado
- **GIVEN** un código incorrecto, vencido o ya usado
- **WHEN** la Dirección confirma el cambio
- **THEN** los datos bancarios no cambian

#### Scenario: Código emitido para otros datos
- **GIVEN** un código pedido para una cuenta
- **WHEN** la Dirección confirma el cambio con una cuenta distinta
- **THEN** los datos bancarios no cambian

#### Scenario: Cuenta enmascarada en el detalle
- **GIVEN** una universidad con cuenta 01020123450000001234
- **WHEN** se consulta su detalle
- **THEN** la cuenta se muestra como ****1234

### Requirement: Universidades disponibles para otras áreas y para la configuración de programas
El sistema MUST ofrecer a la configuración de programas (HU-27) y al Área 1 solo las universidades con convenio Vigente cuya vigencia incluye el día de la consulta, con sus carreras activas. (HU-30 paso 7, CA-27.2, CA-27.3)

#### Scenario: Universidades con convenio vigente para el Área 1
- **GIVEN** una universidad disponible y otra con su convenio vencido
- **WHEN** el servicio del Área 1 consulta las universidades con convenio vigente
- **THEN** solo recibe la universidad disponible, con su identificador, nombre y estado del convenio

#### Scenario: Carreras de una universidad
- **GIVEN** una universidad disponible con una carrera activa y una retirada
- **WHEN** el Área 1 consulta sus carreras
- **THEN** solo recibe la carrera activa

#### Scenario: Universidad inexistente o no disponible
- **GIVEN** una universidad que no existe o cuyo convenio venció
- **WHEN** el Área 1 consulta sus carreras
- **THEN** el servicio responde que no existe

#### Scenario: La configuración de programas usa universidades reales
- **GIVEN** una universidad registrada con convenio Vigente
- **WHEN** el Coordinador consulta las universidades elegibles de su programa
- **THEN** la universidad aparece con sus carreras activas

### Requirement: Universidades aliadas administradas solo por la Dirección con verificación en dos pasos
Solo la Dirección con verificación en dos pasos MUST poder registrar universidades, renovar convenios, agregar o retirar carreras y cambiar datos bancarios. Las consultas de convenios para otras áreas MUST exigir el rol de integración o personal interno con verificación en dos pasos. (RN-12)

#### Scenario: El Coordinador no registra universidades
- **GIVEN** un usuario Coordinador con verificación en dos pasos
- **WHEN** intenta registrar una universidad
- **THEN** el sistema le niega el acceso

#### Scenario: Dirección sin verificación en dos pasos
- **GIVEN** un usuario Dirección sin verificación en dos pasos
- **WHEN** intenta registrar una universidad
- **THEN** el sistema le niega el acceso

### Requirement: Bitácora y eventos sin datos personales ni bancarios
Cada registro, renovación, vencimiento, cambio de carreras y cambio de datos bancarios MUST quedar en la bitácora y en el outbox en la misma transacción que el cambio, sin el correo ni el teléfono del contacto designado ni el número de cuenta completo. (RN-03)

#### Scenario: RN-03 Todo o nada
- **GIVEN** un registro de universidad que falla al guardar
- **WHEN** se revierte la operación
- **THEN** no queda ni la universidad, ni su entrada de bitácora, ni su mensaje de outbox

#### Scenario: Datos personales y bancarios fuera de los eventos
- **GIVEN** una universidad registrada
- **WHEN** se publica `UniversidadAliadaRegistrada`
- **THEN** el contenido no incluye el correo ni el teléfono del contacto ni el número de cuenta
