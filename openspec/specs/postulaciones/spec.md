# postulaciones Specification

## Purpose

Gestión del ciclo de vida de postulaciones y perfil del postulante del Área 1 en ASCENSO: registro y actualización del perfil académico y socioeconómico, validación de convenios vigentes, verificación documental, elegibilidad y confidencialidad de datos sensibles.

## Requirements

### Requirement: Registro del perfil con los campos mínimos

El sistema MUST registrar el perfil solo si están completos los campos mínimos: identificación (tipo y número), correo, teléfono, dirección, universidad, carrera, periodo académico actual, condición académica (Matriculado o Admitido), ingreso familiar y composición familiar. Si falta alguno, MUST NOT guardar nada y MUST señalar cada campo faltante. El perfil registrado MUST quedar asociado a la cuenta y habilitado para postular (RF-01, HU-01 FA-1).

#### Scenario: CA-01.1 Registro válido

- **GIVEN** un postulante con su cuenta y su correo verificados y sin perfil
- **WHEN** guarda su perfil con todos los campos mínimos, una universidad aliada con convenio vigente y una carrera elegible de ese convenio
- **THEN** el perfil queda registrado y asociado a su cuenta
- **AND** el postulante queda habilitado para iniciar una postulación
- **AND** se registra `PerfilDePostulanteRegistrado` en la bitácora

#### Scenario: CA-01.2 Campo mínimo faltante

- **GIVEN** un perfil sin ingreso familiar declarado
- **WHEN** el postulante guarda
- **THEN** el perfil no se registra
- **AND** la respuesta señala el ingreso familiar como obligatorio

#### Scenario: FA-1 Varios campos faltantes

- **GIVEN** un perfil sin teléfono ni dirección
- **WHEN** el postulante guarda
- **THEN** el perfil no se registra
- **AND** la respuesta lista ambos campos para que el formulario conserve lo ya escrito y los señale

### Requirement: Datos socioeconómicos válidos

El sistema MUST rechazar el perfil cuando el ingreso familiar declarado es negativo o cuando la composición familiar no tiene al menos un integrante, y MUST indicar el valor permitido (RF-01, HU-01 FA-2).

#### Scenario: FA-2 Ingreso negativo

- **GIVEN** un perfil con ingreso familiar -100
- **WHEN** el postulante guarda
- **THEN** el perfil no se registra
- **AND** se indica que el ingreso debe ser mayor o igual a cero

#### Scenario: FA-2 Composición familiar vacía

- **GIVEN** un perfil con una composición familiar de cero integrantes
- **WHEN** el postulante guarda
- **THEN** el perfil no se registra
- **AND** se indica que debe haber al menos un integrante

### Requirement: Solo universidades aliadas y carreras elegibles

El sistema MUST ofrecer solo universidades aliadas con convenio Vigente y, para la elegida, solo las carreras elegibles de su convenio. Al guardar, el servidor MUST validar de nuevo ambas, sin confiar en la lista mostrada (RD-105). Si el postulante no encuentra su universidad o carrera, MUST informar que solo pueden postular estudiantes de universidades aliadas en carreras de su convenio (RF-01, HU-01 FA-4).

#### Scenario: CA-01.3 Universidad con convenio vencido

- **GIVEN** una universidad cuyo convenio está vencido
- **WHEN** el postulante abre la lista de universidades
- **THEN** esa universidad no aparece

#### Scenario: CA-01.3 Carrera fuera del convenio

- **GIVEN** una universidad aliada cuyo convenio no incluye Medicina
- **WHEN** el postulante abre la lista de carreras de esa universidad
- **THEN** Medicina no aparece

#### Scenario: RD-105 Universidad no elegible enviada directamente al servicio

- **GIVEN** una solicitud al servicio con una universidad sin convenio vigente
- **WHEN** se intenta guardar el perfil
- **THEN** el perfil no se registra
- **AND** se informa que solo pueden postular estudiantes de universidades aliadas en carreras de su convenio

### Requirement: Identificación única

El sistema MUST NOT registrar dos perfiles con la misma identificación. La identificación MUST compararse normalizada: tipo (V, E o P) más número sin puntos, guiones ni espacios y en mayúsculas (RD-102). Ante un duplicado, el sistema MUST rechazar el registro sin mostrar ningún dato del perfil existente (RF-01, HU-01 paso 8 y FA-3).

#### Scenario: CA-01.4 Identificación ya registrada

- **GIVEN** un perfil existente con la identificación V-12345678
- **WHEN** otro postulante intenta registrar la identificación V-12345678
- **THEN** el registro se rechaza
- **AND** se informa que ya existe un perfil con esa identificación, sin mostrar sus datos

#### Scenario: RD-102 Identificación escrita con otro formato

- **GIVEN** un perfil existente con la identificación V-12345678
- **WHEN** otro postulante intenta registrar "v 12.345.678"
- **THEN** el registro se rechaza por identificación ya registrada

#### Scenario: RD-102 Registros simultáneos con la misma identificación

- **GIVEN** dos postulantes que guardan al mismo tiempo la identificación V-12345678
- **WHEN** ambas solicitudes se procesan
- **THEN** solo una queda registrada
- **AND** la otra se rechaza por identificación ya registrada

### Requirement: Un perfil por cuenta

Cada cuenta de acceso MUST tener a lo sumo un perfil de postulante, identificado por el `sub` del token. Solo una cuenta con el correo verificado MUST poder registrar o actualizar un perfil (RD-101, precondición de HU-01).

#### Scenario: RD-101 Segundo registro desde la misma cuenta

- **GIVEN** una cuenta que ya tiene perfil
- **WHEN** intenta registrar otro perfil
- **THEN** el registro se rechaza e indica que debe actualizar el perfil existente

#### Scenario: RD-101 Cuenta sin correo verificado

- **GIVEN** una cuenta cuyo correo no está verificado
- **WHEN** intenta registrar su perfil
- **THEN** se le niega el acceso

### Requirement: Actualización del perfil

El postulante MUST poder actualizar su perfil con las mismas validaciones del registro. Al guardar cambios, el sistema MUST registrar `PerfilDePostulanteActualizado` con quién, cuándo y los nombres de los campos cambiados, y MUST NOT copiar a la bitácora ni a los eventos los valores de ingreso o composición familiar (RD-104). Si no cambió ningún campo, el sistema MUST NOT registrar el evento. Las postulaciones ya enviadas MUST conservar los datos con que se enviaron (RF-01, HU-01 FA-5, RD-03).

#### Scenario: FA-5 Actualización válida

- **GIVEN** un perfil registrado
- **WHEN** el postulante cambia su teléfono y su ingreso familiar
- **THEN** los cambios se guardan
- **AND** se registra `PerfilDePostulanteActualizado` con los campos "teléfono" e "ingreso familiar", sin sus valores

#### Scenario: FA-5 Actualización inválida

- **GIVEN** un perfil registrado
- **WHEN** el postulante cambia la identificación a una que pertenece a otro perfil
- **THEN** el cambio no se guarda y el perfil queda como estaba

#### Scenario: CA-01.6 Copia al enviar

- **GIVEN** una postulación Recibida enviada con la carrera Ingeniería Informática
- **WHEN** el postulante cambia su carrera en el perfil a Ingeniería Civil
- **THEN** la postulación conserva Ingeniería Informática

### Requirement: Confidencialidad de los datos socioeconómicos

El sistema MUST mostrar el ingreso familiar y la composición familiar solo al propio postulante, al Coordinador responsable de un programa en el que el postulante tiene una postulación enviada y al comité evaluador a través del expediente de una postulación En evaluación (RD-103). Cualquier otro usuario MUST recibir el perfil sin esos datos. Los eventos de integración MUST NOT llevar datos socioeconómicos (RF-01, HU-01 CA-01.5).

#### Scenario: CA-01.5 Usuario sin función sobre sus postulaciones

- **GIVEN** un perfil registrado y un Coordinador de otro programa en el que el postulante no ha postulado
- **WHEN** ese Coordinador consulta el perfil
- **THEN** no ve el ingreso familiar ni la composición familiar

#### Scenario: RD-103 Coordinador responsable

- **GIVEN** un postulante con una postulación Recibida en un programa
- **WHEN** el Coordinador responsable de ese programa consulta el perfil
- **THEN** ve el ingreso familiar y la composición familiar

#### Scenario: RD-103 El propio postulante

- **GIVEN** un perfil registrado
- **WHEN** su dueño lo consulta
- **THEN** ve todos sus datos, incluidos los socioeconómicos

### Requirement: Bitácora del perfil

Cada registro y cada actualización del perfil MUST quedar en la bitácora del Área 1, en la misma transacción que el cambio, con actor, fecha y hora del servidor y evento. Las entradas MUST NOT poder editarse ni eliminarse (RN-03, HU-01 paso 10).

#### Scenario: RN-03 Registro en la bitácora

- **GIVEN** un perfil que se registra correctamente
- **WHEN** termina la operación
- **THEN** la bitácora tiene una entrada `PerfilDePostulanteRegistrado` con el postulante como actor y la hora del servidor

#### Scenario: RN-03 Falla al guardar

- **GIVEN** un error de base de datos al guardar el perfil
- **WHEN** termina la operación
- **THEN** no existe el perfil ni la entrada de bitácora

### Requirement: Consulta autenticada del catálogo de convenios

Postulaciones MUST consultar el catálogo y las carreras con un token de servicio aceptado por Programas en el contrato de HU-30. Si la dependencia falla, el sistema MUST responder con `Area3.NoDisponible` sin modificar el perfil.

#### Scenario: Consultar catálogo con el contrato de Programas

- **GIVEN** una universidad con convenio vigente y una carrera elegible
- **WHEN** Postulaciones consulta el catálogo para un postulante autenticado
- **THEN** usa las rutas de HU-30 con su token de servicio y devuelve los resultados de Programas

#### Scenario: Programas no responde

- **GIVEN** que Programas está fuera de servicio
- **WHEN** el postulante intenta consultar el catálogo
- **THEN** la API devuelve 503 con `Area3.NoDisponible`

### Requirement: Periodo académico al guardar el perfil

Al registrar o actualizar el perfil, Postulaciones MUST guardar el periodo actual devuelto por Calendario. Si cambia al actualizar, MUST incluir `periodoAcademico` entre los campos del evento de actualización. Si Calendario no entrega un periodo, la API MUST devolver 503 con `Area7.NoDisponible` y conservar el perfil tal como estaba.

#### Scenario: Actualizar después de un cambio de periodo

- **GIVEN** un perfil registrado en el periodo 2026-1 y Calendario informa que el actual es 2026-2
- **WHEN** el postulante guarda el perfil
- **THEN** el perfil queda en 2026-2 y el evento de actualización registra el cambio de `periodoAcademico`

#### Scenario: Calendario no entrega el periodo

- **GIVEN** que Calendario no responde o su respuesta no contiene un código utilizable
- **WHEN** el postulante registra o actualiza el perfil
- **THEN** la API devuelve 503 y no guarda el intento

### Requirement: Convocatorias disponibles dentro de su ventana

El sistema MUST listar como convocatorias abiertas solo los ciclos publicados cuya ventana incluye la hora del servidor, incluso si el estado persistido aún es Programado, ordenados por la fecha de cierre más próxima. Por cada ciclo MUST mostrar programa, tipo de cobertura con monto o porcentaje, periodo académico, universidades y carreras elegibles, fecha y hora de cierre y cupo (RF-02, HU-04 pasos 2 y 3).

#### Scenario: CA-04.1 Solo abiertas

- **GIVEN** un ciclo Abierto, uno Programado con apertura futura y uno Cerrado
- **WHEN** el postulante consulta las convocatorias
- **THEN** solo el Abierto aparece como abierto

#### Scenario: Orden por cierre

- **GIVEN** dos ciclos Abiertos que cierran el 2026-11-30 y el 2026-11-27
- **WHEN** el postulante consulta las convocatorias
- **THEN** aparece primero el que cierra el 2026-11-27

#### Scenario: Apertura pendiente del planificador

- **GIVEN** un ciclo publicado cuya apertura ya llegó y cuyo estado aún es Programado
- **WHEN** se consultan la lista y el detalle antes del cierre
- **THEN** el ciclo aparece como abierto y se aplica el indicador de elegibilidad

### Requirement: Detalle de la convocatoria

El detalle de un ciclo publicado dentro de su ventana MUST mostrar los criterios adicionales, cada documento requerido con su carácter obligatorio u opcional, el cupo, la fecha de cierre, la fecha límite de subsanación y la acción Postular (RF-02, HU-04 paso 6).

#### Scenario: CA-04.2 Información completa

- **GIVEN** un ciclo Abierto con dos documentos obligatorios, uno opcional y promedio mínimo 15
- **WHEN** el postulante abre su detalle
- **THEN** ve el promedio mínimo, los tres documentos con su carácter, el cupo, la fecha de cierre y la fecha límite de subsanación

### Requirement: Indicador de elegibilidad

Si el solicitante es un postulante con perfil, el sistema MUST indicar en cada ciclo si su universidad y su carrera están entre las elegibles del programa. Si no lo están, MUST mostrar "Tu carrera no es elegible en este programa" y MUST NOT ofrecer Postular. El indicador solo compara el perfil con la elegibilidad del programa y MUST NOT evaluar promedio ni ingreso (HU-04 paso 4, FA-2, nota).

#### Scenario: CA-04.3 Carrera no elegible

- **GIVEN** un postulante de Ingeniería Informática y un programa que solo admite Medicina
- **WHEN** consulta ese ciclo
- **THEN** se le indica que su carrera no es elegible
- **AND** no se ofrece Postular

#### Scenario: Carrera elegible

- **GIVEN** un postulante de Medicina y un programa que admite Medicina en su universidad
- **WHEN** consulta ese ciclo
- **THEN** se le indica que su universidad y su carrera son elegibles y se ofrece Postular

### Requirement: Sin convocatorias abiertas

Si no hay ciclos dentro de su ventana, el sistema MUST informarlo y MUST mostrar los ciclos Programados con apertura futura (HU-04 FA-1).

#### Scenario: CA-04.4 Sin convocatorias

- **GIVEN** que no hay ciclos Abiertos y hay uno Programado que abre el 2026-12-01 08:00
- **WHEN** el postulante consulta
- **THEN** ve el aviso de que no hay convocatorias abiertas
- **AND** ve el ciclo Programado con su apertura

### Requirement: Acceso a la consulta

La consulta de convocatorias MUST ser accesible sin iniciar sesión; el indicador de elegibilidad MUST calcularse solo con un token de postulante (RD-115). Al elegir Postular sin perfil, el sistema MUST pedir registrar el perfil primero (HU-04 FA-3). Ante un error de carga MUST ofrecerse Reintentar sin salir de la pantalla (FA-4).

#### Scenario: RD-115 Visitante sin sesión

- **GIVEN** un visitante sin sesión
- **WHEN** consulta las convocatorias
- **THEN** ve los ciclos Abiertos sin indicador de elegibilidad

#### Scenario: FA-3 Postulante sin perfil

- **GIVEN** un postulante autenticado sin perfil
- **WHEN** elige Postular en una convocatoria
- **THEN** se le pide registrar el perfil primero

#### Scenario: FA-4 Error al cargar

- **GIVEN** que el servicio no responde al cargar las convocatorias
- **WHEN** el postulante entra a Convocatorias
- **THEN** se informa que no se pudieron cargar y se ofrece Reintentar

### Requirement: Publicación solo por el Coordinador responsable de un programa Vigente

El sistema MUST permitir publicar un ciclo solo al Coordinador responsable del programa, autenticado con verificación en dos pasos, y solo si el programa está Vigente. Si el programa está En configuración o Pendiente de aprobación, MUST NOT ofrecer Nuevo ciclo de postulación y MUST informar que la Dirección debe aprobarlo (RF-02, HU-03 FA-7).

#### Scenario: CA-03.7 Alcance

- **GIVEN** un Coordinador que no es el responsable del programa
- **WHEN** intenta publicar un ciclo de ese programa
- **THEN** se le niega el acceso

#### Scenario: CA-03.8 Programa no vigente

- **GIVEN** un programa Pendiente de aprobación
- **WHEN** el Coordinador responsable intenta publicar un ciclo
- **THEN** se rechaza
- **AND** se informa que el programa debe ser aprobado por la Dirección

#### Scenario: Sesión sin verificación en dos pasos

- **GIVEN** el Coordinador responsable con una sesión sin verificación en dos pasos
- **WHEN** intenta publicar un ciclo
- **THEN** se le niega el acceso

#### Scenario: Formulario en el portal

- **GIVEN** el Coordinador responsable con verificación en dos pasos en un programa Vigente
- **WHEN** abre Nuevo ciclo de postulación
- **THEN** ve los periodos registrados, el cupo disponible precargado y la configuración de elegibilidad aprobada en solo lectura

### Requirement: Fechas coherentes del ciclo

El sistema MUST rechazar la publicación si la apertura está en el pasado o si no se cumple apertura < cierre < fecha límite de subsanación, indicando la fecha que viola el orden. Si el Coordinador elige abrir de inmediato, la apertura MUST ser la hora del servidor al publicar (RF-02, HU-03 FA-1, RD-109).

#### Scenario: CA-03.3 Cierre anterior a la apertura

- **GIVEN** un ciclo con el cierre anterior a la apertura
- **WHEN** se publica
- **THEN** se rechaza e indica la fecha de cierre

#### Scenario: CA-03.3 Subsanación anterior al cierre

- **GIVEN** un ciclo con la fecha límite de subsanación anterior al cierre
- **WHEN** se publica
- **THEN** se rechaza e indica la fecha límite de subsanación

#### Scenario: FA-1 Apertura en el pasado

- **GIVEN** un ciclo con la apertura ayer
- **WHEN** se publica
- **THEN** se rechaza e indica la fecha de apertura

#### Scenario: RD-109 Apertura inmediata

- **GIVEN** un ciclo con la opción de abrir de inmediato
- **WHEN** se publica
- **THEN** el ciclo queda Abierto con la apertura igual a la hora del servidor

### Requirement: Cupo dentro del disponible del programa

El cupo del ciclo MUST ser mayor que cero y no exceder el cupo disponible del programa, informado por Programas al publicar o modificar (RD-112). Programas considera las reservas vigentes que ocupan cupo. Si se excede, el sistema MUST mostrar el disponible y su desglose de ocupación (RF-02, HU-03 FA-2).

#### Scenario: CA-03.4 Cupo excedido

- **GIVEN** un programa con cupo de becarios 25, 3 ofertas emitidas vigentes y 2 becas vigentes
- **WHEN** se publica un ciclo con cupo 21
- **THEN** se rechaza
- **AND** se muestra el cupo disponible 20 con el desglose 25, 3 y 2

#### Scenario: FA-2 Cupo cero

- **GIVEN** un ciclo con cupo 0
- **WHEN** se publica
- **THEN** se rechaza

### Requirement: Documentos requeridos

El ciclo MUST tener al menos un documento requerido marcado como obligatorio. La constancia de inscripción o admisión que acredita la condición declarada en HU-01 MUST ser obligatoria. Cada tipo de documento MUST aparecer una sola vez en el ciclo (RD-111) (RF-02, HU-03 FA-3).

#### Scenario: CA-03.5 Sin documento obligatorio

- **GIVEN** un ciclo cuyos documentos requeridos son todos opcionales
- **WHEN** se publica
- **THEN** se rechaza y se pide marcar al menos uno como obligatorio

#### Scenario: RD-111 Tipo de documento repetido

- **GIVEN** un ciclo con "constancia de ingresos" dos veces
- **WHEN** se publica
- **THEN** se rechaza indicando el tipo repetido

#### Scenario: Falta la constancia académica obligatoria

- **GIVEN** un ciclo con documentos obligatorios que no incluyen una constancia de inscripción o admisión
- **WHEN** el Coordinador intenta publicarlo
- **THEN** la publicación se rechaza y se identifica la constancia faltante

### Requirement: Ventanas sin superposición

El sistema MUST rechazar un ciclo cuya ventana [apertura, cierre) se superponga con la de otro ciclo del mismo programa, indicando el ciclo con el que choca (RD-110). Dos publicaciones simultáneas del mismo programa MUST NOT dejar ventanas superpuestas (RF-02, HU-03 FA-4).

#### Scenario: FA-4 Ventana superpuesta

- **GIVEN** un ciclo del programa del 2026-11-10 al 2026-11-24
- **WHEN** se publica otro ciclo del mismo programa del 2026-11-20 al 2026-12-05
- **THEN** se rechaza e indica el ciclo con el que choca

#### Scenario: RD-110 Ciclos contiguos

- **GIVEN** un ciclo del programa que cierra el 2026-11-24 23:59
- **WHEN** se publica otro que abre el 2026-11-25 00:00
- **THEN** se publica

#### Scenario: Ventanas consecutivas

- **GIVEN** un ciclo que cierra a las 10:00
- **WHEN** se publica otro ciclo del programa que abre a las 10:00
- **THEN** la comprobación de solapamiento permite la nueva ventana

### Requirement: Publicación y elegibilidad heredada

Un ciclo válido MUST quedar Programado, o Abierto si la apertura es inmediata, ligado al programa y a un periodo académico registrado, y MUST registrarse `CicloDePostulacionPublicado`. Universidades, carreras, cobertura, duración y condiciones de permanencia MUST heredarse del programa aprobado y MUST NOT editarse en el ciclo (RF-02, HU-03 paso 6).

#### Scenario: CA-03.1 Publicación válida

- **GIVEN** un programa Vigente con cupo disponible 20
- **WHEN** el Coordinador publica un ciclo con apertura 2026-11-10 08:00, cierre 2026-11-24 23:59, subsanación 2026-11-30 23:59, cupo 15 y dos documentos obligatorios
- **THEN** el ciclo queda Programado
- **AND** se registra `CicloDePostulacionPublicado`

#### Scenario: CA-03.9 Elegibilidad heredada

- **GIVEN** un programa cuya configuración aprobada admite solo Ingeniería Informática
- **WHEN** se publica un ciclo
- **THEN** la convocatoria muestra esa carrera como elegible
- **AND** la solicitud no admite cambiar universidades ni carreras

### Requirement: Criterios adicionales informativos

Los criterios adicionales (promedio mínimo y umbral de ingreso familiar) MUST ser opcionales; si se indican, el promedio MUST estar entre 0 y 20 y el umbral MUST ser mayor que cero (RD-114). El sistema MUST publicarlos sin verificarlos automáticamente (HU-03 nota, D-02).

#### Scenario: RD-114 Promedio fuera de rango

- **GIVEN** un ciclo con promedio mínimo 25
- **WHEN** se publica
- **THEN** se rechaza indicando el rango permitido

### Requirement: Apertura y cierre automáticos

Un proceso programado MUST cambiar el ciclo a Abierto al llegar su apertura y a Cerrado al llegar su cierre, registrando ambos cambios en bitácora con actor Sistema. HU-07 publica `CicloDePostulacionCerrado` una vez procesadas las postulaciones. La admisión de envíos MUST decidirse por la ventana y la hora del servidor, aunque el proceso aún no haya corrido (RD-113) (RF-02, HU-03 pasos 7 y 8).

#### Scenario: CA-03.2 Apertura y cierre automáticos

- **GIVEN** un ciclo Programado
- **WHEN** llega su fecha de apertura
- **THEN** pasa a Abierto y se registra `CicloDePostulacionAbierto`
- **AND** cuando llega su fecha de cierre pasa a Cerrado y se registra `CicloDePostulacionCerrado`

#### Scenario: RD-113 Proceso retrasado

- **GIVEN** un ciclo cuyo cierre fue hace 30 segundos y el proceso aún no lo marcó Cerrado
- **WHEN** un postulante intenta enviar
- **THEN** el envío se rechaza por estar fuera de la ventana

#### Scenario: Ejecución repetida

- **GIVEN** un ciclo que ya está Abierto
- **WHEN** el proceso de apertura se ejecuta de nuevo
- **THEN** no se registra un segundo `CicloDePostulacionAbierto`

### Requirement: Edición solo en Programado

El Coordinador MUST poder modificar cualquier dato de un ciclo Programado con las mismas validaciones de la publicación, registrando `CicloDePostulacionModificado`. Con el ciclo Abierto o Cerrado, el sistema MUST NOT cambiar fechas, cupo ni documentos requeridos y MUST informar el motivo (RD-04, RN-14, HU-03 FA-5 y FA-6).

#### Scenario: FA-5 Editar un ciclo Programado

- **GIVEN** un ciclo Programado
- **WHEN** el Coordinador cambia el cupo de 15 a 18 con disponible 20
- **THEN** el cambio se guarda y se registra `CicloDePostulacionModificado`

#### Scenario: CA-03.6 Inmutabilidad en ventana

- **GIVEN** un ciclo Abierto
- **WHEN** el Coordinador intenta cambiar la fecha de cierre
- **THEN** se rechaza e informa que las ventanas no se extienden

### Requirement: Consulta del ciclo para otras áreas

El sistema MUST exponer a los servicios internos autenticados el ciclo con su identificador, programa, periodo, apertura, cierre, fecha límite de subsanación y estado (contrato consumido por el Área 2).

#### Scenario: Consulta del Área 2

- **GIVEN** un ciclo Cerrado
- **WHEN** el servicio de Evaluación consulta el ciclo con un token de servicio
- **THEN** recibe su programa, su periodo y su apertura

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

### Requirement: Lista de documentos requeridos y avance

El sistema MUST mostrar al postulante cada tipo de documento requerido por el ciclo con su carácter obligatorio u opcional, su estado (Sin cargar, Cargado, Aprobado o Rechazado) y el avance "N de M obligatorios cargados" (RF-03, HU-06 paso 2).

#### Scenario: CA-06.4 Avance

- **GIVEN** una postulación con 4 documentos obligatorios y uno ya cargado
- **WHEN** el postulante carga el segundo
- **THEN** el avance muestra "2 de 4 obligatorios cargados"

### Requirement: Validación del archivo

El sistema MUST aceptar solo archivos de un tipo de documento requerido por el ciclo, en formato PDF, JPG o PNG y dentro del tamaño máximo configurado (5 MB por defecto). El formato MUST verificarse por la firma de los bytes del archivo, no solo por la extensión (RD-120). Si no cumple, el sistema MUST NOT almacenarlo y MUST indicar los formatos y tamaño permitidos (RD-01, HU-06 FA-1).

#### Scenario: CA-06.2 Formato no permitido

- **GIVEN** un archivo .docx
- **WHEN** el postulante lo carga
- **THEN** se rechaza y se indican los formatos PDF, JPG y PNG

#### Scenario: CA-06.3 Tamaño excedido

- **GIVEN** un límite de 5 MB
- **WHEN** se carga un archivo de 8 MB
- **THEN** se rechaza e indica el tamaño máximo

#### Scenario: RD-120 Extensión engañosa

- **GIVEN** un ejecutable renombrado como "notas.pdf"
- **WHEN** el postulante lo carga
- **THEN** se rechaza por formato no permitido

#### Scenario: Tipo no requerido

- **GIVEN** un ciclo que no pide "carta de recomendación"
- **WHEN** se intenta cargar un documento de ese tipo
- **THEN** se rechaza

### Requirement: Almacenamiento en el servicio de archivos de la Fundación

Un archivo válido MUST almacenarse en Firebase asociado a la postulación, al tipo y a la versión, y solo después el documento MUST quedar Cargado con esa versión vigente y registrarse `DocumentoCargado`. Si el almacenamiento o el registro fallan, el documento MUST quedar como estaba y el postulante MUST poder reintentar (RN-13, RD-122, HU-06 pasos 5 a 7, FA-2).

#### Scenario: CA-06.1 Carga válida

- **GIVEN** un PDF de 2 MB y un límite de 5 MB
- **WHEN** el postulante lo carga como "constancia de ingresos"
- **THEN** queda Cargado, almacenado en el servicio de archivos de la Fundación y asociado a ese tipo
- **AND** se registra `DocumentoCargado` con postulación, tipo, versión 1, fecha y hora

#### Scenario: FA-2 Falla al almacenar

- **GIVEN** que el servicio de archivos no responde
- **WHEN** el postulante carga un archivo válido
- **THEN** se informa que el archivo no se guardó
- **AND** el documento no cambia de estado y no se registra `DocumentoCargado`

### Requirement: Reemplazo con historial de versiones

Reemplazar un documento MUST crear una versión nueva vigente en estado Cargado y conservar la anterior en el historial, sin borrarla del servicio de archivos. Cada documento MUST tener exactamente una versión vigente (RD-121) y se MUST registrar `DocumentoReemplazado` con las versiones anterior y nueva (HU-06 FA-3, D-06).

#### Scenario: CA-06.5 Versión anterior conservada

- **GIVEN** un documento ya cargado en versión 1
- **WHEN** el postulante lo reemplaza
- **THEN** la versión 2 queda vigente
- **AND** la versión 1 sigue consultable en el historial

### Requirement: Momentos en que se puede cargar

El sistema MUST permitir cargar o reemplazar documentos solo dentro de la ventana del ciclo según la hora del servidor. En preparación se admiten cargas y reemplazos; en Recibida, solo reemplazos de documentos ya cargados. Con el ciclo Cerrado, MUST NOT permitir cargar ni reemplazar por esta vía; la subsanación es HU-09 (HU-05 FA-7, HU-06 FA-4).

#### Scenario: FA-7 Reemplazo después de enviar con el ciclo Abierto

- **GIVEN** una postulación Recibida y el ciclo Abierto
- **WHEN** el postulante reemplaza un documento cargado
- **THEN** la versión nueva queda vigente y la anterior se conserva

#### Scenario: FA-4 Ciclo cerrado

- **GIVEN** una postulación Recibida y el ciclo Cerrado
- **WHEN** el postulante intenta cargar o reemplazar un documento
- **THEN** no se permite

### Requirement: Acceso a los documentos

Un documento MUST poder descargarse solo por el dueño de la postulación, el Coordinador responsable del programa y, para postulaciones En evaluación, el comité evaluador por el expediente. La descarga MUST hacerse con un enlace firmado de corta duración, nunca con la ruta pública del archivo (RD-123, HU-06 CA-06.6).

Las rutas de listado y enlace MUST aplicar políticas explícitas y verificar el alcance sobre el expediente antes de devolver documentos.

#### Scenario: CA-06.6 Acceso ajeno

- **GIVEN** un documento de una postulación
- **WHEN** otro postulante con correo verificado intenta obtener el listado o el enlace de descarga
- **THEN** la API devuelve `404`

#### Scenario: RD-123 Enlace firmado

- **GIVEN** el titular con correo verificado o un Coordinador responsable con segundo factor y sin conflicto de interés
- **WHEN** solicita descargar un documento de su alcance
- **THEN** recibe un enlace firmado que vence en 5 minutos

#### Scenario: Credenciales insuficientes para leer documentos

- **GIVEN** una solicitud de listado o de enlace
- **WHEN** no hay un JWT válido
- **THEN** la API devuelve `401`
- **AND** con un JWT válido que no satisface la política de la ruta devuelve `403`

#### Scenario: Cliente interno de Evaluación

- **GIVEN** el cliente interno configurado de Evaluación con rol `ServicioInterno`
- **WHEN** solicita un enlace para un expediente En evaluación
- **THEN** la API devuelve el enlace firmado
- **AND** devuelve `404` para otro estado o si quien solicita el enlace es otro cliente con rol `ServicioInterno`
- **AND** devuelve `403` al cliente interno de Evaluación si solicita el listado

#### Scenario: Coordinador con conflicto de interés

- **GIVEN** un Coordinador responsable del programa con segundo factor y un conflicto de interés con el postulante
- **WHEN** solicita el listado o un enlace de descarga
- **THEN** la API devuelve `403`

### Requirement: Recibidas pasan a En verificación al cerrar el ciclo

Cuando un ciclo pasa a Cerrado, el sistema MUST cambiar cada postulación Recibida de ese ciclo a En verificación y registrar `PostulacionEnVerificacion` con actor Sistema. Al terminar, ninguna postulación del ciclo MUST quedar Recibida (RF-03, RF-04, HU-07 pasos 2 y 3, D-01).

#### Scenario: CA-07.1 Transición al cierre

- **GIVEN** un ciclo con 50 postulaciones Recibidas y cierre 2026-11-24 23:59
- **WHEN** llega esa hora
- **THEN** el ciclo queda Cerrado
- **AND** las 50 postulaciones quedan En verificación con un `PostulacionEnVerificacion` cada una

#### Scenario: Sin saltos

- **GIVEN** un ciclo que todavía está Abierto
- **WHEN** se ejecuta el proceso de cierre
- **THEN** ninguna postulación de ese ciclo cambia de estado

### Requirement: Postulaciones en preparación quedan sin efecto

Al cerrar el ciclo, cada postulación en preparación MUST quedar sin efecto: no pasa a ningún estado del PRD, MUST NOT poder enviarse y deja de contar para RD-02. El sistema MUST registrar `PostulacionSinEfecto` en la bitácora (RD-125, HU-07 paso 4, HU-05 FA-4).

#### Scenario: CA-07.3 No enviadas

- **GIVEN** una postulación en preparación sin enviar
- **WHEN** el ciclo cierra
- **THEN** no pasa a ningún estado del PRD
- **AND** ya no puede enviarse

### Requirement: Retiradas intactas y retiro simultáneo

El proceso MUST NOT cambiar las postulaciones Retiradas. Si un retiro y el cierre ocurren a la vez sobre la misma postulación, MUST prevalecer el primer cambio registrado y la postulación MUST quedar en un solo estado (RN-26, HU-07 FA-1 y FA-4).

#### Scenario: CA-07.2 Retiradas intactas

- **GIVEN** una postulación Retirada en el ciclo
- **WHEN** el ciclo cierra
- **THEN** sigue Retirada

#### Scenario: FA-4 Retiro simultáneo

- **GIVEN** una postulación Recibida cuyo postulante confirma el retiro en el mismo instante del cierre
- **WHEN** ambos cambios se procesan
- **THEN** la postulación queda Retirada o En verificación, nunca ambas
- **AND** solo se registra el evento del cambio que prevaleció
- **AND** si ganó el cierre, se rechaza la confirmación de retiro sobre Recibida; HU-13 permite confirmar de nuevo desde En verificación

### Requirement: Proceso idempotente y reanudable

El proceso MUST procesar cada postulación en su propia transacción y solo si sigue en el estado de origen. Si se interrumpe o se ejecuta dos veces para el mismo cierre, cada postulación MUST tener un solo `PostulacionEnVerificacion` y una sola notificación; el resumen del ciclo MUST emitirse una sola vez (RD-124, HU-07 FA-3).

#### Scenario: CA-07.4 Sin duplicados

- **GIVEN** que el proceso se ejecuta dos veces para el mismo cierre
- **WHEN** termina la segunda ejecución
- **THEN** cada postulación tiene un solo `PostulacionEnVerificacion` y una sola notificación

#### Scenario: FA-3 Proceso interrumpido

- **GIVEN** un proceso interrumpido después de procesar 20 de 50 postulaciones
- **WHEN** se reanuda
- **THEN** procesa solo las 30 que siguen Recibidas
- **AND** el Coordinador recibe un solo resumen con el total de 50

### Requirement: Notificaciones del cierre

Cada postulación que pasa a En verificación MUST publicar el evento con la fecha límite de subsanación para notificar al postulante. Al terminar el ciclo, el sistema MUST notificar una sola vez al Coordinador el total de postulaciones en verificación e informar cuando el total sea cero. Solo MUST indicar que no se recibieron postulaciones si no existió ningún envío (RF-29, HU-07 pasos 5 y 6, FA-2, RD-131).

#### Scenario: CA-07.5 Notificación al postulante

- **GIVEN** una postulación que pasa a En verificación en un ciclo con subsanación hasta 2026-11-30 23:59
- **WHEN** se procesa
- **THEN** el postulante recibe un correo con la fecha límite 2026-11-30 23:59

#### Scenario: FA-2 Ciclo sin postulaciones

- **GIVEN** un ciclo en el que no se envió ninguna postulación
- **WHEN** cierra
- **THEN** el ciclo queda Cerrado
- **AND** el Coordinador recibe el aviso de que no se recibieron postulaciones

#### Scenario: RD-131 Resumen al Coordinador

- **GIVEN** un ciclo con 50 postulaciones Recibidas
- **WHEN** termina el proceso de cierre
- **THEN** el Coordinador recibe un solo resumen con 50 postulaciones en verificación

### Requirement: Bandeja de verificación

El sistema MUST mostrar al Coordinador responsable del programa, autenticado con verificación en dos pasos, las postulaciones En verificación del ciclo con número, postulante y cantidad de documentos Cargados, Aprobados y Rechazados. Al abrir una, MUST mostrar cada documento con tipo, carácter, estado, versión vigente e historial de versiones con sus motivos (RF-03, HU-08 pasos 1 a 4, FA-5).

#### Scenario: Bandeja del ciclo

- **GIVEN** un ciclo con 3 postulaciones En verificación y 1 Retirada
- **WHEN** el Coordinador responsable abre la bandeja
- **THEN** ve las 3 postulaciones con sus conteos de documentos

#### Scenario: FA-5 Documento reemplazado

- **GIVEN** un documento rechazado que el postulante reemplazó
- **WHEN** el Coordinador abre la postulación
- **THEN** ve la versión nueva Cargada y la rechazada en el historial con su motivo

#### Scenario: CA-08.6 Comité sin acceso

- **GIVEN** un Miembro del comité evaluador
- **WHEN** intenta abrir la bandeja de verificación
- **THEN** se le niega el acceso

### Requirement: Aprobar un documento

El Coordinador MUST poder aprobar la versión vigente Cargada de un documento; el documento queda Aprobado y se MUST registrar `DocumentoAprobado` con documento, versión, Coordinador, fecha y hora. La constancia obligatoria MUST acreditar la condición declarada de Matriculado o Admitido. Cuando todos los obligatorios están Aprobados, la postulación MUST quedar marcada como documentación verificada, sin cambiar de estado (RF-03, HU-08 pasos 5 a 7).

#### Scenario: CA-08.1 Aprobar

- **GIVEN** un documento Cargado de una postulación En verificación
- **WHEN** el Coordinador lo aprueba
- **THEN** queda Aprobado
- **AND** el evento registra quién y cuándo

#### Scenario: Documentación verificada

- **GIVEN** una postulación con 3 obligatorios, 2 ya Aprobados
- **WHEN** el Coordinador aprueba el tercero
- **THEN** la postulación queda marcada como documentación verificada y sigue En verificación

### Requirement: Rechazar un documento con motivo

Todo rechazo MUST tener un motivo no vacío, sin contar espacios, de hasta 500 caracteres (RD-128). El documento queda Rechazado, se MUST registrar `DocumentoRechazado` con el motivo y se MUST notificar al postulante el documento, el motivo y la fecha límite de subsanación vigente (RN-16, HU-08 FA-1 y FA-2).

#### Scenario: CA-08.2 Rechazar con motivo

- **GIVEN** un documento Cargado
- **WHEN** el Coordinador lo rechaza con el motivo "Constancia sin sello de la universidad"
- **THEN** queda Rechazado
- **AND** el postulante recibe un correo con ese motivo y la fecha límite de subsanación

#### Scenario: CA-08.3 Motivo obligatorio

- **GIVEN** un rechazo con el motivo vacío o solo con espacios
- **WHEN** se confirma
- **THEN** no se registra y se señala que el motivo es obligatorio

#### Scenario: Constancia que no acredita la condición declarada

- **GIVEN** una postulación que declara la condición Admitido y una constancia que no la acredita
- **WHEN** el Coordinador rechaza la constancia por ese motivo
- **THEN** la versión queda Rechazada y el postulante recibe el motivo y el plazo vigente

### Requirement: Revisión de la versión vigente

El Coordinador MUST revisar solo la versión vigente indicada en la solicitud; si el postulante la reemplazó mientras tanto, la acción MUST rechazarse con el estado actual (RD-126). Una versión ya Aprobada o Rechazada MUST NOT volver a decidirse (RD-127).

#### Scenario: RD-126 Versión desactualizada

- **GIVEN** un Coordinador que abrió la versión 1 y el postulante subió la versión 2
- **WHEN** el Coordinador aprueba la versión 1
- **THEN** se rechaza la acción e indica que hay una versión nueva por revisar

#### Scenario: RD-127 Decisión definitiva

- **GIVEN** una versión Aprobada
- **WHEN** el Coordinador intenta rechazarla
- **THEN** no se permite

### Requirement: Solo En verificación y dentro del plazo

El sistema MUST permitir aprobar o rechazar solo documentos de postulaciones En verificación y solo antes de la fecha límite vigente: la propia de la postulación si fue reabierta (HU-11) o la del ciclo. Vencido el plazo, MUST informar que la verificación terminó (RF-03, HU-08 FA-3).

#### Scenario: CA-08.4 Fuera de plazo

- **GIVEN** un ciclo cuya fecha límite de subsanación ya pasó
- **WHEN** el Coordinador intenta aprobar o rechazar
- **THEN** se rechaza la acción e informa que la verificación terminó

#### Scenario: CA-08.5 Solo En verificación

- **GIVEN** una postulación Recibida o En evaluación
- **WHEN** el Coordinador intenta verificar sus documentos
- **THEN** no se permite

#### Scenario: Fecha límite propia

- **GIVEN** una postulación reabierta hasta 2026-12-03 en un ciclo cuya subsanación venció el 2026-11-30
- **WHEN** el Coordinador revisa un documento el 2026-12-02
- **THEN** se permite

### Requirement: Conflicto de interés del Coordinador

Si el Coordinador tiene un conflicto de interés declarado con el postulante, el sistema MUST NOT mostrarle la postulación en la bandeja ni permitirle decidir sobre sus documentos, y MUST indicar que otra persona responsable debe verificarla (RN-02, HU-08 FA-4).

#### Scenario: FA-4 Conflicto de interés declarado

- **GIVEN** un Coordinador con un conflicto de interés declarado con un postulante
- **WHEN** abre la bandeja del ciclo
- **THEN** no ve la postulación de ese postulante
- **AND** si intenta abrirla directamente se le indica que otra persona responsable debe verificarla

### Requirement: Aviso de documentación por corregir

Al abrir una postulación con documentos Rechazados, el sistema MUST mostrar al postulante cada documento rechazado con su motivo y la fecha límite de subsanación vigente (RN-16, HU-09 paso 2).

#### Scenario: CA-09.1 Ver el motivo

- **GIVEN** un documento Rechazado con el motivo "Ilegible"
- **WHEN** el postulante abre su postulación
- **THEN** ve el documento, el motivo "Ilegible" y la fecha límite de subsanación

### Requirement: Reemplazo de un documento rechazado dentro del plazo

El sistema MUST permitir reemplazar un documento cuya versión vigente está Rechazada, obligatorio u opcional (RD-129), solo con la postulación En verificación y antes de la fecha límite vigente según la hora del servidor. El archivo MUST validarse como en la carga (RD-01) y almacenarse como versión nueva Cargada; se MUST registrar `DocumentoReemplazado` (RN-16, HU-09 pasos 3 a 6, FA-2).

#### Scenario: CA-09.2 Reemplazo en plazo

- **GIVEN** la fecha límite 2026-11-30 23:59 y un documento Rechazado
- **WHEN** el postulante lo reemplaza el 2026-11-28 con un PDF válido
- **THEN** queda Cargado con la versión nueva
- **AND** el Coordinador es notificado de un documento subsanado por revisar

#### Scenario: FA-2 Archivo inválido

- **GIVEN** un documento Rechazado dentro del plazo
- **WHEN** el postulante sube un archivo .docx
- **THEN** no se almacena, se indican formatos y tamaño permitidos y el documento sigue Rechazado

#### Scenario: RD-129 Opcional rechazado

- **GIVEN** un documento opcional Rechazado dentro del plazo
- **WHEN** el postulante lo reemplaza
- **THEN** queda Cargado con la versión nueva

### Requirement: Plazo de subsanación sin extensión

Vencida la fecha límite vigente, el sistema MUST mostrar el documento rechazado y su motivo, MUST NOT ofrecer Reemplazar documento y MUST informar que la fecha límite pasó (RN-14, HU-09 FA-1).

#### Scenario: CA-09.3 Reemplazo fuera de plazo

- **GIVEN** la fecha límite 2026-11-30 23:59
- **WHEN** el postulante intenta reemplazar el documento el 2026-12-01
- **THEN** no se permite e informa que la fecha límite pasó

### Requirement: Historial de la subsanación

La versión rechazada MUST conservarse con su motivo y su archivo, y el Coordinador MUST ver ambas versiones. Si la versión nueva también se rechaza, el postulante MUST poder reemplazarla otra vez mientras no venza el plazo, sin límite de intentos (D-06, HU-09 FA-3).

#### Scenario: CA-09.4 Historial

- **GIVEN** un documento reemplazado
- **WHEN** el Coordinador lo consulta
- **THEN** ve la versión rechazada con su motivo y la versión nueva

#### Scenario: FA-3 Nuevo rechazo

- **GIVEN** una versión 2 rechazada dentro del plazo
- **WHEN** el postulante sube una versión 3
- **THEN** la versión 3 queda Cargada y las versiones 1 y 2 siguen en el historial

### Requirement: Solo documentos rechazados

Con el ciclo Cerrado, el sistema MUST NOT permitir reemplazar documentos cuya versión vigente esté Cargada o Aprobada (HU-09 FA-4).

#### Scenario: CA-09.5 Solo rechazados

- **GIVEN** un documento Aprobado con el ciclo Cerrado
- **WHEN** el postulante intenta reemplazarlo
- **THEN** no se permite

### Requirement: Primera carga de obligatorios durante una reapertura

Cuando HU-11 reabra la subsanación, el dueño MUST poder cargar por primera vez un obligatorio faltante antes de su fecha propia. Se aplican las validaciones de HU-06. La primera versión queda Cargada, se registra `DocumentoCargado` y el Coordinador recibe un aviso para revisarla.

#### Scenario: Faltante sin versión

- **GIVEN** una postulación reabierta en plazo con un obligatorio sin versión
- **WHEN** el dueño sube un archivo válido
- **THEN** se registra la primera versión Cargada y se avisa al Coordinador

#### Scenario: Faltante fuera de reapertura

- **GIVEN** una postulación sin reapertura vigente
- **WHEN** se intenta cargar un obligatorio sin versión por subsanación
- **THEN** se rechaza la carga

### Requirement: Completitud documental al vencer la subsanación

Cada obligatorio MUST tener una versión vigente Cargada o Aprobada. Un obligatorio Rechazado sin reemplazo cuenta como faltante y los opcionales MUST NOT influir. La postulación completa MUST pasar a En evaluación, registrar `PostulacionEnEvaluacion` y notificar el resultado al postulante (RN-15, HU-10, D-02).

#### Scenario: CA-10.1 Completa pasa a evaluación

- **GIVEN** una postulación En verificación con sus 3 obligatorios Aprobados
- **WHEN** vence la fecha límite de subsanación
- **THEN** queda En evaluación
- **AND** se registra `PostulacionEnEvaluacion` con actor Sistema y se notifica al postulante

#### Scenario: CA-10.3 Opcional rechazado no bloquea

- **GIVEN** una postulación con todos los obligatorios Aprobados y un opcional Rechazado
- **WHEN** vence la fecha límite
- **THEN** queda En evaluación

#### Scenario: FA-2 Documentos sin revisar

- **GIVEN** una postulación con un obligatorio Cargado que el Coordinador no revisó
- **WHEN** vence la fecha límite
- **THEN** queda En evaluación
- **AND** el Coordinador recibe el aviso con ese documento como pasado sin revisión

### Requirement: Postulaciones incompletas quedan No elegible

Una postulación que no cumple la completitud MUST quedar No elegible con el motivo "Documentación incompleta" y la lista de documentos faltantes o rechazados, y se MUST registrar `PostulacionNoElegible`. El postulante MUST recibir una notificación con el motivo y MUST poder consultar ese motivo y esa lista, y la postulación MUST NOT aparecer en la bandeja del comité (RF-04, HU-10 FA-1).

#### Scenario: CA-10.2 Rechazado sin reemplazo

- **GIVEN** una postulación con un obligatorio "constancia de ingresos" Rechazado sin versión nueva
- **WHEN** vence la fecha límite
- **THEN** queda No elegible con el motivo "Documentación incompleta" y el documento "constancia de ingresos"

#### Scenario: CA-10.4 Motivo visible

- **GIVEN** una postulación No elegible
- **WHEN** el postulante la consulta
- **THEN** ve el motivo y la lista de documentos

#### Scenario: CA-10.5 Invisible al comité

- **GIVEN** una postulación No elegible
- **WHEN** el servicio de Evaluación solicita las postulaciones En evaluación del ciclo
- **THEN** no la recibe

### Requirement: Momento y alcance del proceso

El proceso MUST ejecutarse solo cuando la hora del servidor alcanza la fecha límite vigente: la del ciclo o, para postulaciones reabiertas en HU-11, su fecha propia (RD-130). El proceso del ciclo MUST esperar a que HU-07 termine el cierre. MUST procesar solo postulaciones En verificación; Recibidas y Retiradas MUST NOT cambiar (RN-26, HU-10 FA-3, CA-10.6, CA-10.7).

#### Scenario: CA-10.6 No antes de tiempo

- **GIVEN** una fecha límite que aún no vence
- **WHEN** se ejecuta el proceso
- **THEN** ninguna postulación del ciclo pasa a En evaluación ni a No elegible

#### Scenario: CA-10.7 Sin saltos

- **GIVEN** una postulación Recibida
- **WHEN** se ejecuta el proceso
- **THEN** no la cambia a En evaluación

#### Scenario: FA-3 Retirada

- **GIVEN** una postulación Retirada del ciclo
- **WHEN** se ejecuta el proceso
- **THEN** sigue Retirada

#### Scenario: RD-130 Fecha propia

- **GIVEN** una postulación reabierta hasta 2026-12-03 en un ciclo que ya se procesó
- **WHEN** llega el 2026-12-03 al vencer esa hora
- **THEN** se evalúa la completitud solo de esa postulación

#### Scenario: Cierre sin terminar al vencer la subsanación

- **GIVEN** un ciclo vencido cuyo proceso HU-07 sigue incompleto
- **WHEN** corre la completitud
- **THEN** se difiere el procesamiento y el resumen hasta que HU-07 complete el cierre

### Requirement: Proceso idempotente con resumen único

El proceso MUST usar una transacción por postulación y procesar solo las que siguen En verificación; al reanudarse o repetirse MUST NOT repetir cambios ni notificaciones. Al terminar el ciclo, MUST enviar al Coordinador un solo resumen con cuántas pasaron a En evaluación, cuántas quedaron No elegible y qué documentos pasaron sin revisar (RD-124, RD-131, HU-10 paso 7, FA-4).

#### Scenario: FA-4 Proceso interrumpido

- **GIVEN** un proceso interrumpido después de resolver 10 de 30 postulaciones
- **WHEN** se reanuda
- **THEN** resuelve solo las 20 que siguen En verificación
- **AND** cada postulación tiene un solo evento de resultado

#### Scenario: RD-131 Resumen al Coordinador

- **GIVEN** un ciclo con 25 postulaciones completas y 5 incompletas
- **WHEN** termina el proceso
- **THEN** el Coordinador recibe un solo resumen con 25 En evaluación y 5 No elegible

### Requirement: Postulaciones En evaluación para el Área 2

El sistema MUST exponer a los servicios internos autenticados las postulaciones En evaluación de un ciclo y el expediente de cada una (datos de la copia del perfil y enlaces firmados de sus documentos vigentes). El expediente MUST responder no encontrado para una postulación que no está En evaluación (CA-10.5, contrato con el Área 2).

#### Scenario: Expediente de una postulación En evaluación

- **GIVEN** una postulación En evaluación
- **WHEN** el servicio de Evaluación solicita su expediente con un token de servicio
- **THEN** recibe los datos de la copia del perfil y los enlaces de sus documentos vigentes

#### Scenario: Expediente de una No elegible

- **GIVEN** una postulación No elegible
- **WHEN** el servicio de Evaluación solicita su expediente
- **THEN** recibe no encontrado

### Requirement: Anulación con justificación y destino

El Coordinador responsable, con verificación en dos pasos, MUST poder anular el resultado de una postulación No elegible indicando una justificación no vacía (máx. 1 000 caracteres) y un destino: Admitir a evaluación o Reabrir subsanación. Sin justificación, el sistema MUST NOT aplicar la anulación (RF-04, HU-11 pasos 1 a 4, FA-2).

#### Scenario: CA-11.3 Justificación obligatoria

- **GIVEN** una postulación No elegible
- **WHEN** el Coordinador confirma la anulación sin justificación
- **THEN** no se aplica y se señala que la justificación es obligatoria

#### Scenario: Solo No elegible

- **GIVEN** una postulación En evaluación
- **WHEN** el Coordinador intenta anular su resultado No elegible
- **THEN** no se permite

### Requirement: Admitir a evaluación

Con el destino Admitir a evaluación, la postulación MUST pasar a En evaluación, se MUST registrar `ResultadoNoElegibleAnulado` con Coordinador, fecha y hora, justificación, destino y estados anterior y nuevo, y se MUST notificar al postulante que fue admitida a evaluación (HU-11 pasos 5 y 6).

#### Scenario: CA-11.1 Admitir a evaluación

- **GIVEN** una postulación No elegible
- **WHEN** el Coordinador anula con la justificación "Constancia entregada en físico el 2026-11-29" y elige admitir
- **THEN** queda En evaluación
- **AND** la bitácora registra Coordinador, fecha y hora, justificación y estados No elegible y En evaluación

### Requirement: Reabrir la subsanación

Con una fecha propia futura, el sistema MUST reabrir la postulación en En verificación, conservar sus versiones y registrar `ResultadoNoElegibleAnulado` con la justificación, los estados y la fecha. MUST notificar qué debe cargar el postulante y hasta cuándo. HU-10 MUST reevaluar solo esa postulación cuando llegue su fecha propia (RD-133, D-08, HU-11 FA-1 y FA-4).

#### Scenario: CA-11.2 Reabrir subsanación

- **GIVEN** una postulación No elegible
- **WHEN** el Coordinador reabre la subsanación hasta 2026-12-03
- **THEN** queda En verificación
- **AND** el postulante puede reemplazar documentos hasta esa fecha

#### Scenario: FA-4 Fecha en el pasado

- **GIVEN** una postulación No elegible
- **WHEN** el Coordinador reabre con una fecha límite de ayer
- **THEN** se rechaza la fecha y la postulación sigue No elegible

### Requirement: Solo antes del ranking

El sistema MUST permitir la anulación solo si el ranking del ciclo no se ha emitido (RD-132). La emisión y la anulación MUST coordinarse por ciclo. La ausencia de `RankingEmitido` en la proyección MUST NOT bastar para confirmar una anulación. Si ya se emitió, MUST NOT ofrecer la acción y MUST informar que el ranking fue emitido. Una postulación reabierta que vuelve a quedar No elegible MUST poder anularse otra vez antes del ranking (RD-134) (HU-11 FA-3).

#### Scenario: CA-11.4 Después del ranking

- **GIVEN** un ciclo con ranking emitido
- **WHEN** el Coordinador intenta anular
- **THEN** no se permite e informa que el ranking del ciclo ya fue emitido

#### Scenario: RD-134 Segunda anulación

- **GIVEN** una postulación reabierta que volvió a quedar No elegible y un ciclo sin ranking emitido
- **WHEN** el Coordinador la anula con justificación
- **THEN** se aplica la anulación

#### Scenario: El ranking se emitió y el evento sigue en tránsito

- **GIVEN** un ranking emitido aún ausente de la proyección del Área 1
- **WHEN** el Coordinador confirma la anulación
- **THEN** la postulación sigue No elegible y no se registra la anulación

### Requirement: Conflicto de interés y alcance

El sistema MUST NOT permitir la anulación a un Coordinador que no es el responsable del programa o que tiene un conflicto de interés declarado con el postulante (RN-02, HU-11 FA-5).

#### Scenario: FA-5 Conflicto de interés

- **GIVEN** un Coordinador con conflicto de interés declarado con el postulante
- **WHEN** intenta anular su resultado No elegible
- **THEN** no se permite

### Requirement: Bitácora inmutable de la anulación

La entrada `ResultadoNoElegibleAnulado` MUST quedar en la bitácora de forma permanente; ningún usuario ni servicio MUST poder editarla ni borrarla (RN-03, HU-11 CA-11.5).

#### Scenario: CA-11.5 Bitácora inmutable

- **GIVEN** una anulación registrada
- **WHEN** cualquier usuario intenta editarla o borrarla
- **THEN** no se permite y la entrada queda igual

### Requirement: Lista de mis postulaciones

El sistema MUST listar al postulante autenticado solo sus postulaciones, con número, programa, ciclo, periodo académico, estado actual y fecha del último cambio. Una en preparación MUST mostrarse como "No enviada" con la fecha de cierre del ciclo y la acción Continuar solo mientras el ciclo admita envíos; una postulación sin efecto MUST verse como "No enviada" sin acción; sin postulaciones, MUST informarlo y enlazar a las convocatorias abiertas (HU-12 paso 2, FA-1, FA-3).

#### Scenario: FA-1 Sin postulaciones

- **GIVEN** un postulante sin postulaciones
- **WHEN** entra a Mis postulaciones
- **THEN** se le informa que no tiene postulaciones y se enlaza a las convocatorias abiertas

#### Scenario: FA-3 Postulación en preparación

- **GIVEN** una postulación en preparación en un ciclo que cierra el 2026-11-24 23:59
- **WHEN** el postulante consulta sus postulaciones
- **THEN** aparece como "No enviada" con esa fecha de cierre y la acción Continuar

#### Scenario: Borrador después del cierre

- **GIVEN** una postulación en preparación con el ciclo vencido o una postulación que quedó sin efecto
- **WHEN** su dueño consulta Mis postulaciones
- **THEN** la ve como «No enviada» sin la acción Continuar

### Requirement: Estado con los nombres del PRD y su historial

El detalle MUST mostrar el estado actual con uno de los nombres Recibida, En verificación, En evaluación, No elegible, Otorgada, Rechazada o Retirada, y la secuencia de etapas con la fecha y hora en que alcanzó cada una, a partir del historial de cambios de estado (RN-26, HU-12 paso 4).

#### Scenario: CA-12.1 Estado y fechas

- **GIVEN** una postulación que pasó a Recibida el 2026-11-15 y a En verificación el 2026-11-24
- **WHEN** el postulante la consulta
- **THEN** ve En verificación como estado actual y ambas fechas

#### Scenario: CA-12.2 Nombres del PRD

- **GIVEN** cualquier postulación enviada
- **WHEN** el postulante la consulta
- **THEN** su estado se muestra con uno de los siete nombres del PRD

### Requirement: Documentos y próxima acción

El detalle MUST mostrar cada documento con su estado (Cargado, Aprobado o Rechazado) y, para los rechazados, el motivo, la fecha límite vigente y la acción Reemplazar documento solo en En verificación y dentro del plazo vigente. Una reapertura MUST mostrar la opción de primera carga para los obligatorios que falten. MUST mostrar la próxima acción esperada con su fecha límite, si existe (RD-135, HU-12 pasos 5 y 6).

#### Scenario: CA-12.3 Documento rechazado

- **GIVEN** un documento "constancia de ingresos" Rechazado con subsanación hasta el 30/11
- **WHEN** el postulante consulta
- **THEN** ve el motivo, la fecha límite y la acción Reemplazar documento
- **AND** la próxima acción dice "Reemplaza la constancia de ingresos antes del 30/11"

#### Scenario: RD-135 Sin acción pendiente

- **GIVEN** una postulación En evaluación
- **WHEN** el postulante la consulta
- **THEN** no se muestra ninguna acción pendiente

### Requirement: Resultado No elegible y Otorgada

Si la postulación está No elegible, el sistema MUST mostrar el motivo y la lista de documentos faltantes o rechazados. Si está Otorgada, MUST enlazar a la oferta de beca para responderla (RF-04, HU-12 FA-2 y FA-4).

#### Scenario: FA-2 No elegible

- **GIVEN** una postulación No elegible por documentación incompleta
- **WHEN** el postulante la consulta
- **THEN** ve el motivo y la lista de documentos

#### Scenario: FA-4 Otorgada

- **GIVEN** una postulación Otorgada
- **WHEN** el postulante la consulta
- **THEN** ve el enlace a la oferta de beca

### Requirement: Resultados finales desde otras áreas

El sistema MUST cambiar una postulación En evaluación a Rechazada al recibir `PostulacionRechazada` del Área 2 o `PostulacionRechazadaPorDobleBeneficio` del Área 3, y a Otorgada al recibir `OfertaEmitida` del Área 3, conservando el identificador de oferta, una sola vez por evento, registrando el cambio en la bitácora y en el historial. Un evento para una postulación que no está En evaluación MUST ignorarse y registrarse para soporte (RN-26).

#### Scenario: Evento de rechazo

- **GIVEN** una postulación En evaluación
- **WHEN** llega `PostulacionRechazada` del Área 2
- **THEN** queda Rechazada con la fecha del evento en su historial

#### Scenario: Evento repetido

- **GIVEN** un `OfertaEmitida` ya procesado
- **WHEN** llega de nuevo el mismo evento
- **THEN** no se registra un segundo cambio

#### Scenario: Oferta emitida por Programas

- **GIVEN** una postulación En evaluación
- **WHEN** llega OfertaEmitida con su identificador de oferta
- **THEN** queda Otorgada con enlace a esa oferta

### Requirement: Confidencialidad y acceso propio

El sistema MUST NOT mostrar al postulante puntuaciones, comentarios ni nombres de evaluadores. Una postulación de otra persona MUST responder como no encontrada, por la interfaz o por llamada directa al servicio (RF-08, HU-12 FA-5).

#### Scenario: CA-12.4 Evaluaciones ocultas

- **GIVEN** una postulación En evaluación con puntuaciones registradas en el Área 2
- **WHEN** el postulante la consulta
- **THEN** no ve puntuaciones, comentarios ni nombres de evaluadores

#### Scenario: CA-12.5 Solo lo propio

- **GIVEN** un postulante autenticado
- **WHEN** solicita una postulación que no es suya
- **THEN** se le niega el acceso

### Requirement: Retiro desde Recibida o En verificación

El postulante MUST poder retirar su postulación solo si está Recibida o En verificación. Al confirmar, con motivo opcional de hasta 500 caracteres, la postulación MUST quedar Retirada y se MUST registrar `PostulacionRetirada` con postulante, estado previo, motivo, fecha y hora. Si no confirma, nada cambia (RF-05, HU-13 pasos 2 a 6, FA-2).

#### Scenario: CA-13.1 Retiro permitido

- **GIVEN** una postulación En verificación
- **WHEN** el postulante confirma el retiro con el motivo "Cambié de universidad"
- **THEN** queda Retirada
- **AND** la bitácora registra fecha, hora, estado previo En verificación y el motivo

#### Scenario: FA-2 Cancelar

- **GIVEN** una postulación Recibida
- **WHEN** el postulante no confirma el retiro
- **THEN** la postulación sigue Recibida

### Requirement: Sin retiro después de iniciada la evaluación

El sistema MUST NOT ofrecer ni aceptar el retiro de una postulación En evaluación o en un estado posterior, y MUST informar que la evaluación comenzó. Una postulación en preparación MUST NOT retirarse; se abandona y queda sin efecto al cierre del ciclo (RD-137) (HU-13 FA-1).

#### Scenario: CA-13.2 Retiro bloqueado

- **GIVEN** una postulación En evaluación
- **WHEN** el postulante intenta retirarla
- **THEN** no se permite e informa que la evaluación comenzó

#### Scenario: RD-137 En preparación

- **GIVEN** una postulación en preparación
- **WHEN** el postulante intenta retirarla
- **THEN** no se ofrece el retiro

### Requirement: Retiro concurrente con otros cambios

El sistema MUST verificar el estado de nuevo al confirmar, serializando el retiro con los procesos de cierre y completitud. La confirmación MUST indicar el estado que vio el postulante. Si ese estado cambió, el sistema MUST rechazar la confirmación e informar el estado actual. Si el cierre la dejó En verificación, se permite una nueva confirmación desde ese estado (RN-26, HU-13 FA-3).

#### Scenario: CA-13.4 Concurrencia

- **GIVEN** una postulación que pasa a En evaluación mientras el postulante confirma el retiro
- **WHEN** se procesa el retiro
- **THEN** se rechaza
- **AND** la postulación queda En evaluación

#### Scenario: El cierre gana la concurrencia

- **GIVEN** una postulación que cambia de Recibida a En verificación durante la confirmación
- **WHEN** llega la confirmación asociada a Recibida
- **THEN** se rechaza e informa En verificación, desde donde el dueño puede confirmar de nuevo

### Requirement: Retiro irreversible

Una postulación Retirada MUST NOT cambiar a ningún otro estado, por ningún usuario ni proceso (RN-26, HU-13 CA-13.3).

#### Scenario: CA-13.3 Irreversible

- **GIVEN** una postulación Retirada
- **WHEN** cualquier usuario o proceso intenta devolverla a otro estado
- **THEN** no se permite

### Requirement: Historial y nueva postulación

La postulación Retirada MUST seguir visible en el historial del postulante y en los reportes del ciclo, y MUST NOT contar para RD-02: con el ciclo Abierto, el postulante MUST poder crear una nueva postulación en él (RD-136, HU-13 FA-4).

#### Scenario: CA-13.5 Historial

- **GIVEN** una postulación Retirada
- **WHEN** la Fundación consulta el historial del postulante o los reportes del ciclo
- **THEN** aparece como retirada

#### Scenario: FA-4 Nueva postulación al mismo ciclo

- **GIVEN** una postulación Retirada en un ciclo que sigue Abierto
- **WHEN** el postulante elige Postular en ese ciclo
- **THEN** se crea una nueva postulación en preparación

### Requirement: Notificaciones y acceso

El sistema MUST notificar el retiro al postulante y, si estaba En verificación, al Coordinador del programa. Un retiro sobre una postulación ajena MUST rechazarse como no encontrada (HU-13 paso 7, FA-5).

#### Scenario: Aviso al Coordinador

- **GIVEN** una postulación En verificación
- **WHEN** el postulante la retira
- **THEN** el evento indica que debe avisarse al Coordinador

#### Scenario: FA-5 Acceso por API

- **GIVEN** un postulante autenticado
- **WHEN** llama al servicio para retirar una postulación ajena
- **THEN** se rechaza

### Requirement: Consulta de becas vigentes al iniciar una postulación

Cuando el postulante elige Postular en un ciclo Abierto, el sistema MUST consultar sus becas por identificación en todos los programas antes de crear la postulación. Una beca MUST contar como vigente solo si está Otorgada, Activa, Suspendida o Renovada (RF-01, HU-02 pasos 2 y 3, RD-05).

#### Scenario: CA-02.1 Sin becas vigentes

- **GIVEN** un postulante sin becas vigentes
- **WHEN** elige postular a un ciclo Abierto
- **THEN** puede crear la postulación

#### Scenario: CA-02.5 Becas no vigentes no cuentan

- **GIVEN** un postulante cuya única beca está Concluida o Revocada
- **WHEN** elige postular a un ciclo Abierto de un programa sin acumulación
- **THEN** puede continuar

#### Scenario: CA-02.6 Suspendida sí cuenta

- **GIVEN** un postulante con una beca Suspendida en el periodo 2026-1
- **WHEN** elige postular a un ciclo del periodo 2026-1 de un programa sin acumulación
- **THEN** se bloquea el inicio de la postulación

### Requirement: Regla A, mismo periodo sin acumulación

El sistema MUST bloquear el inicio de la postulación cuando el postulante tiene una beca vigente en el mismo periodo académico del ciclo destino y el programa destino no permite acumulación. MUST mostrar "Ya tienes una beca vigente en el periodo {periodo} en el programa {programa}; este programa no permite acumulación" con la beca que causa el bloqueo (RF-01, HU-02 FA-1, RD-108).

#### Scenario: CA-02.2 Mismo periodo sin acumulación

- **GIVEN** un postulante con una beca Activa en el periodo 2026-1 del programa "Talento UCAB"
- **WHEN** elige postular a un ciclo del periodo 2026-1 de un programa que no permite acumulación
- **THEN** no se crea la postulación
- **AND** se muestra el mensaje con el periodo 2026-1 y el programa "Talento UCAB"

#### Scenario: Regla A con beca de otro periodo

- **GIVEN** un postulante con una beca parcial Activa en el periodo 2025-2
- **WHEN** elige postular a un ciclo del periodo 2026-1 de un programa parcial sin acumulación
- **THEN** puede continuar

### Requirement: Regla A con acumulación permitida

Si el postulante tiene una beca vigente en el mismo periodo y el programa destino permite acumulación, el sistema MUST permitir continuar siempre que no se viole la Regla B, y la postulación MUST quedar marcada con acumulación e indicar la beca vigente con la que se acumula. La marca MUST conservarse al enviar (RF-01, HU-02 FA-2, HU-05 nota).

#### Scenario: CA-02.3 Acumulación permitida

- **GIVEN** un postulante con una beca parcial Activa en 2026-1
- **WHEN** postula en 2026-1 a un programa de cobertura parcial que permite acumulación
- **THEN** puede continuar
- **AND** la postulación queda marcada con acumulación e indica la beca con la que se acumula

### Requirement: Regla B, nunca dos coberturas completas

El sistema MUST bloquear el inicio de la postulación cuando el postulante tiene una beca vigente de cobertura completa y el programa destino es de cobertura completa, aunque el programa permita acumulación y sin importar el periodo académico de la beca (RN-01, HU-02 FA-3, RD-106). Si se violan ambas reglas, el sistema MUST informar la Regla B (RD-108).

#### Scenario: CA-02.4 Dos coberturas completas

- **GIVEN** un postulante con una beca de cobertura completa Activa
- **WHEN** postula a un programa de cobertura completa que permite acumulación
- **THEN** no se crea la postulación
- **AND** se informa que no se pueden tener dos becas de cobertura completa vigentes

#### Scenario: RD-106 Cobertura completa en otro periodo

- **GIVEN** un postulante con una beca de cobertura completa Renovada en el periodo 2025-2
- **WHEN** postula a un ciclo del periodo 2026-1 de un programa de cobertura completa
- **THEN** no se crea la postulación por la Regla B

#### Scenario: RD-106 Cobertura completa anterior sin vigencia concurrente

- **GIVEN** que la única beca del postulante es de cobertura completa, corresponde a un periodo anterior y está Concluida o Revocada
- **WHEN** el postulante inicia una postulación a otro programa de cobertura completa en un ciclo Abierto
- **THEN** se crea un borrador sin marca de acumulación

#### Scenario: RD-106 Completa vigente y destino parcial con acumulación

- **GIVEN** un postulante con una beca de cobertura completa Activa en 2026-1
- **WHEN** postula en 2026-1 a un programa de cobertura parcial que permite acumulación
- **THEN** puede continuar con la marca de acumulación

### Requirement: Bitácora del bloqueo

Todo bloqueo MUST registrar `PostulacionBloqueadaPorDobleBeneficio` con postulante, programa destino, ciclo, beca vigente que causó el bloqueo y regla aplicada (A o B), aunque no se cree la postulación. El mensaje se muestra en pantalla y MUST NOT enviarse notificación (RN-03, HU-02 bitácora).

#### Scenario: FA-1 Bloqueo registrado

- **GIVEN** un bloqueo por la Regla A
- **WHEN** termina la verificación
- **THEN** la bitácora tiene `PostulacionBloqueadaPorDobleBeneficio` con la beca causante y la regla "A"
- **AND** no existe ninguna postulación del postulante en ese ciclo

### Requirement: Falla cerrada ante servicios no disponibles

Si no se puede consultar el historial de becas o la configuración del programa destino, el sistema MUST NOT permitir continuar y MUST informar que la verificación no está disponible y que puede reintentar. El sistema MUST NOT registrar un bloqueo en ese caso (RD-107).

#### Scenario: RD-107 Servicio de becas caído

- **GIVEN** que el servicio de becas no responde
- **WHEN** el postulante elige Postular
- **THEN** no se crea la postulación
- **AND** se informa que la verificación no está disponible y puede reintentar

### Requirement: Emisión de identificación normalizada en eventos de perfil del postulante

The system MUST include the normalized `Identificacion` value (`{Tipo}-{NumeroNormalizado}`) in both `PerfilDePostulanteRegistrado` and `PerfilDePostulanteActualizado` events without exposing contact or socioeconomic values (RD-25, contract §4.1).

#### Scenario: Alta de perfil emite PerfilDePostulanteRegistrado con identificacion normalizada
- **WHEN** un postulante registra su perfil con tipo y número de identificación válidos
- **THEN** el evento `PerfilDePostulanteRegistrado` en outbox y bitácora contiene `Identificacion` normalizada (p. ej. `V-12345678`) y omite valores de contacto y datos socioeconómicos

#### Scenario: Actualización de perfil emite PerfilDePostulanteActualizado con identificacion sin valores socioeconómicos
- **WHEN** un postulante actualiza su perfil
- **THEN** el evento `PerfilDePostulanteActualizado` contiene la `Identificacion` vigente normalizada y los nombres de `CamposCambiados`, sin incluir `correo`, `telefono`, `direccion`, `ingresoFamiliar` ni `integrantes`

### Requirement: Endpoints internos de contacto, búsqueda para conflicto y uso de periodo

The system MUST expose `GET /internos/personas/{personaId}/contacto` (`ServicioInterno`), `GET /internos/postulantes/buscar` (`ServicioInterno` or `DeclararConflictoDeInteres` + 2FA, max 20, RD-25), and `GET /internos/periodos/{codigo}/en-uso` (`ServicioInterno`, strict `AAAA-N`) in `Ascenso.Postulaciones`.

#### Scenario: GET /internos/personas/{personaId}/contacto devuelve contacto con nombre desde Área 7 o 503 si falla
- **WHEN** un cliente `ServicioInterno` consulta `/internos/personas/{personaId}/contacto`
- **THEN** responde `200` con `{ personaId, cuentaId, nombre, correo, telefono }` resolviendo `nombre` desde Área 7 (sin dirección ni datos socioeconómicos), `404` si no existe, `400` si el id es vacío y `503` si Área 7 no responde

#### Scenario: GET /internos/postulantes/buscar filtra por término y alcance sin exponer datos sensibles
- **WHEN** se consulta `/internos/postulantes/buscar?termino=&programaId=` con `ServicioInterno` o personal con 2FA y `DeclararConflictoDeInteres`
- **THEN** responde `200` con máximo 20 registros `{ personaId, postulacionId, nombre, identificacion, programaId, nombrePrograma }` dentro del alcance autorizado, `400` si `termino` tiene menos de 2 caracteres, `403` sin permiso o fuera de alcance, y nunca incluye datos socioeconómicos ni de contacto

#### Scenario: GET /internos/periodos/{codigo}/en-uso valida AAAA-N e informa si existen ciclos ligados
- **WHEN** `administracion-calendario` (`ServicioInterno`) consulta `/internos/periodos/{codigo}/en-uso`
- **THEN** responde `400` si `codigo` no cumple `AAAA-N` o `200 { codigo, enUso, motivo }` indicando `true` si existe algún ciclo en ese periodo (en cualquier estado)

### Requirement: Ruta pública autenticada de búsqueda de postulantes para conflictos de interés (HU-79)

`PostulantesController` MUST exponer `GET /postulantes/buscar` protegida con `PoliticasDeAutorizacion.PersonalConSegundoFactor`, ejecutando `BuscarPostulantesParaConflictoQuery` con `esServicioInterno: false` para devolver solo datos mínimos de identificación sin expediente ni datos socioeconómicos, y MUST conservar `GET /internos/postulantes/buscar` para integración interna.

#### Scenario: Personal con segundo factor consulta candidatos por término

- **WHEN** un usuario de personal autenticado con segundo factor (`amr=otp`) invoca `GET /postulantes/buscar?termino=V-123`
- **THEN** Postulaciones responde `200 OK` con la proyección mínima autorizada (sin expediente, correo, teléfono, dirección ni datos socioeconómicos)

#### Scenario: Postulante o personal sin segundo factor recibe 403

- **WHEN** un usuario con rol `Postulante` o un usuario de personal sin `amr=otp` invoca `GET /postulantes/buscar?termino=V-123`
- **THEN** Postulaciones responde `403 Forbidden`

#### Scenario: Solicitud sin token recibe 401

- **WHEN** un cliente sin cabecera `Authorization` invoca `GET /postulantes/buscar?termino=V-123`
- **THEN** Postulaciones responde `401 Unauthorized`

#### Scenario: Ruta interna de búsqueda permanece disponible para M2M

- **WHEN** un servicio con rol `ServicioInterno` invoca `GET /internos/postulantes/buscar?termino=V-123` directamente contra Postulaciones
- **THEN** el endpoint interno conserva su comportamiento y política `BusquedaDePostulantes`
