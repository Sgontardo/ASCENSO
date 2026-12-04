## ADDED Requirements

### Requirement: Inicio de la postulación

Al elegir Postular, el sistema MUST ejecutar la verificación de no doble beneficio y MUST crear la postulación en preparación solo si el ciclo admite envíos con la hora del servidor, el postulante tiene perfil y su universidad y carrera están entre las elegibles del programa. En preparación es una etapa interna que se muestra como "No enviada" (RF-02, HU-05 pasos 1 a 4, D-01).

#### Scenario: FA-1 Doble beneficio

- **GIVEN** un postulante con una beca Activa en el mismo periodo y un programa sin acumulación
- **WHEN** elige Postular
- **THEN** no se crea la postulación
- **AND** se registra `PostulacionBloqueadaPorDobleBeneficio`

#### Scenario: CA-05.4 Ciclo Programado

- **GIVEN** un ciclo Programado
- **WHEN** el postulante intenta crear una postulación por acceso directo
- **THEN** no se crea e informa la fecha de apertura

#### Scenario: Avance de obligatorios

- **GIVEN** un ciclo Abierto con 4 documentos obligatorios
- **WHEN** el postulante crea la postulación
- **THEN** queda en preparación y muestra "0 de 4 obligatorios cargados"

### Requirement: Una postulación vigente por ciclo

Un postulante MUST tener a lo sumo una postulación vigente por ciclo; una postulación en preparación cuenta como vigente y una Retirada o sin efecto no (RD-02, RD-116). Si ya tiene una, el sistema MUST NOT crear otra y MUST llevarlo a la existente. Dos solicitudes simultáneas MUST dejar una sola postulación (HU-05 FA-2).

#### Scenario: CA-05.5 Una por ciclo

- **GIVEN** un postulante con una postulación Recibida en un ciclo
- **WHEN** intenta crear otra en el mismo ciclo
- **THEN** no se crea
- **AND** se le indica su postulación existente

#### Scenario: RD-116 Doble clic en Postular

- **GIVEN** dos solicitudes simultáneas del mismo postulante para el mismo ciclo
- **WHEN** ambas se procesan
- **THEN** existe una sola postulación en preparación

### Requirement: Envío dentro de la ventana con la hora del servidor

El sistema MUST aceptar el envío solo si la hora del servidor está dentro de la ventana del ciclo (apertura ≤ ahora < cierre), sin importar la hora del dispositivo. Si el ciclo cerró, MUST informar "El ciclo cerró el {fecha y hora}" y la postulación en preparación queda sin efecto al procesarse el cierre (RN-14, HU-05 paso 7, FA-4).

#### Scenario: CA-05.4 Ciclo Cerrado

- **GIVEN** un ciclo que pasó a Cerrado
- **WHEN** el postulante intenta enviar
- **THEN** se rechaza el envío e informa la fecha y hora de cierre

#### Scenario: CA-05.6 Hora del servidor

- **GIVEN** un envío cuya hora local del dispositivo está dentro de la ventana pero la hora del servidor ya pasó el cierre
- **WHEN** se envía
- **THEN** se rechaza

#### Scenario: Envío en el instante del cierre

- **GIVEN** una postulación en preparación con todos los obligatorios
- **WHEN** se valida el envío exactamente a la hora de cierre
- **THEN** se rechaza y no se registra PostulacionRecibida

### Requirement: Documentos obligatorios completos

El sistema MUST aceptar el envío solo si cada documento obligatorio del ciclo tiene una versión vigente cargada; los opcionales MUST NOT bloquear. Si falta alguno, MUST listar los faltantes y conservar la postulación en preparación (RN-15, HU-05 paso 8, FA-3).

#### Scenario: CA-05.2 Falta un obligatorio

- **GIVEN** una postulación en preparación con 2 de 3 obligatorios
- **WHEN** el postulante la envía
- **THEN** no pasa a Recibida
- **AND** se le indica el documento faltante

#### Scenario: CA-05.3 Opcionales no bloquean

- **GIVEN** una postulación con todos los obligatorios y ningún opcional
- **WHEN** se envía
- **THEN** queda Recibida

### Requirement: Postulación Recibida

Un envío válido MUST dejar la postulación Recibida con fecha y hora de recepción del servidor, un número de postulación único con formato `POS-{año}-{secuencia de 6 dígitos}` (RD-117), la copia de los datos del perfil (RD-03) y la marca de acumulación si la tenía. Antes de aceptar, MUST validar de nuevo la universidad y carrera del perfil (RD-118) (RF-03, HU-05 paso 9).

#### Scenario: CA-05.1 Envío válido

- **GIVEN** un ciclo Abierto con 3 documentos obligatorios y una postulación en preparación con los 3 cargados
- **WHEN** el postulante la envía
- **THEN** queda Recibida con fecha y hora de recepción y un número como POS-2026-000123

#### Scenario: CA-01.6 Copia del perfil

- **GIVEN** una postulación enviada con la carrera Ingeniería Informática
- **WHEN** el postulante cambia la carrera de su perfil
- **THEN** la postulación conserva Ingeniería Informática

#### Scenario: Acumulación conservada

- **GIVEN** una postulación en preparación marcada con acumulación
- **WHEN** se envía
- **THEN** queda Recibida con la marca de acumulación

#### Scenario: RD-118 Carrera deja de ser elegible

- **GIVEN** un postulante que cambió su carrera a una no elegible del programa después de crear la postulación
- **WHEN** envía la postulación
- **THEN** se rechaza el envío e informa que su carrera no es elegible

### Requirement: Envío único y concurrente

Un segundo envío de una postulación ya Recibida MUST rechazarse sin cambiar nada (RD-119). El envío y el cierre del ciclo sobre la misma postulación MUST serializarse; prevalece el primero que se registre y la postulación queda en un solo estado (RN-26).

#### Scenario: RD-119 Doble envío

- **GIVEN** una postulación ya Recibida
- **WHEN** llega otra solicitud de envío
- **THEN** se rechaza
- **AND** hay un solo `PostulacionRecibida`

### Requirement: Bitácora y notificación de la recepción

Al quedar Recibida, el sistema MUST registrar `PostulacionRecibida` con postulante, ciclo, fecha y hora y documentos enviados, y MUST publicar el evento para que el postulante reciba "Postulación recibida" con número, programa, fecha de recepción y próximo paso (verificación después del cierre) (RN-03, RF-29, HU-05 paso 10).

#### Scenario: CA-05.7 Notificación

- **GIVEN** una postulación que pasa a Recibida
- **WHEN** termina el envío
- **THEN** el evento `PostulacionRecibida` lleva número, programa, fecha de recepción y próximo paso
- **AND** el postulante recibe un correo con el número de postulación y el próximo paso

### Requirement: Datos conservados y formulario inmutable

Los datos y documentos guardados de una postulación en preparación MUST conservarse si se interrumpe la conexión, y el postulante MUST poder continuar donde quedó. Después del envío, los datos del formulario MUST NOT modificarse. El dueño MUST poder reemplazar un documento ya cargado conforme a HU-06 mientras la postulación siga Recibida y el ciclo esté dentro de su ventana (HU-05 FA-6 y FA-7).

#### Scenario: FA-6 Conexión interrumpida

- **GIVEN** una postulación en preparación con 2 documentos cargados
- **WHEN** el postulante vuelve después de perder la conexión
- **THEN** ve la postulación con los 2 documentos y puede continuar

#### Scenario: FA-7 Formulario después del envío

- **GIVEN** una postulación Recibida
- **WHEN** se intenta modificar sus datos
- **THEN** no se permite

#### Scenario: FA-7 Reemplazo después del envío

- **GIVEN** una postulación Recibida con un documento cargado y el ciclo dentro de su ventana
- **WHEN** el dueño reemplaza ese documento
- **THEN** la nueva versión queda vigente, la anterior sigue en el historial y los datos del formulario enviado se conservan
