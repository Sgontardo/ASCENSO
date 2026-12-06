## ADDED Requirements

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
