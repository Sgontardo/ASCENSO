# Spec Delta

## ADDED Requirements

### Requirement: Consulta del caso límite y sus opciones
El Coordinador responsable o la Jefatura activa del comité MUST poder consultar el detalle de un caso límite del ranking Preliminar. En `Empate` MUST mostrar las postulaciones empatadas, su puntaje, evaluaciones con comentarios, monto y los `N` cupos en disputa; en `PresupuestoInsuficiente` MUST mostrar la que no cabe, presupuesto restante y las siguientes cuyo monto sí cabe. Si el decisor tiene conflicto con algún involucrado MUST negar el acceso. (HU-23 paso 2, FA-1, FA-4, RD-100)

#### Scenario: Consulta de empate en la línea de corte
- **GIVEN** un ranking Preliminar con un caso límite `Empate` entre 3 postulaciones de 78,50 y 1 cupo en disputa
- **WHEN** el Coordinador responsable o la Jefatura sin conflictos abre el caso límite
- **THEN** ve las 3 postulaciones empatadas con su puntaje consolidado, evaluaciones Enviadas con comentarios, monto estimado y `N = 1` cupo en disputa

#### Scenario: FA-1 Consulta de presupuesto insuficiente
- **GIVEN** un ranking Preliminar con `PresupuestoInsuficiente` (presupuesto restante 800,00, siguiente postulación de 1.000,00 y otra posterior de 700,00)
- **WHEN** el decisor consulta el caso límite
- **THEN** ve la postulación de 1.000,00 que no cabe, el presupuesto restante de 800,00 y la candidata posterior de 700,00 que sí cabe

#### Scenario: FA-4 Consulta negada por conflicto de interés del decisor
- **GIVEN** un caso límite en que el decisor tiene conflicto declarado con al menos uno de los postulantes involucrados
- **WHEN** intenta consultar o resolver ese caso límite
- **THEN** el servidor le niega el acceso para que decida el otro rol (Coordinador o Jefatura)

### Requirement: Resolver empate en la línea de corte
En `Empate` con `M` postulaciones y `N` cupos en disputa, el decisor MUST seleccionar exactamente `N` involucradas con justificación no vacía por cada una y dentro del presupuesto restante. Las seleccionadas MUST pasar a `DentroDelCorte`, las demás encabezar `ListaDeEspera` en el orden indicado y actualizarse `LineaDeCorte`. Sin justificación MUST responder `"Es obligatorio justificar la decisión final"`. (RF-10, CA-23.1 a CA-23.3, FA-2, FA-3, FA-5, RD-96, RD-98)

#### Scenario: CA-23.1 Empate resuelto
- **GIVEN** 3 postulantes empatados con 78,50, montos dentro del presupuesto restante y 1 cupo en disputa
- **WHEN** el Coordinador selecciona 1 postulación con justificación e indica el orden de las otras dos para lista de espera
- **THEN** la seleccionada queda en `DentroDelCorte`, las otras dos encabezan `ListaDeEspera` en ese orden y el caso queda resuelto

#### Scenario: CA-23.2 y FA-2 Cantidad distinta de N
- **GIVEN** un empate con 1 cupo en disputa
- **WHEN** el decisor intenta seleccionar 0 o 2 postulaciones
- **THEN** el sistema rechaza la operación sin guardar ni resolver el caso

#### Scenario: CA-23.3 y FA-3 Justificación vacía
- **GIVEN** un empate con 1 cupo en disputa
- **WHEN** el decisor selecciona 1 postulación sin justificación o con solo espacios
- **THEN** el sistema la rechaza con el mensaje `"Es obligatorio justificar la decisión final"` y no guarda cambios

#### Scenario: FA-5 Selección excede el presupuesto restante
- **GIVEN** un empate con 2 cupos en disputa, presupuesto restante de 1.500,00 y postulantes empatados de 1.000,00 y 900,00
- **WHEN** el decisor intenta confirmar una selección cuya suma supera 1.500,00
- **THEN** el sistema rechaza la selección indicando el presupuesto restante de 1.500,00

### Requirement: Resolver caso límite por presupuesto insuficiente
En `PresupuestoInsuficiente`, el decisor MUST poder dejar el cupo sin asignar con justificación obligatoria, o seleccionar una o más postulaciones posteriores de `ListaDeEspera` que quepan en el cupo y presupuesto restantes con justificación por cada una. La postulación que no cupo MUST quedar primera en `ListaDeEspera` y las seleccionadas pasar a `DentroDelCorte`. (RF-10, FA-1, CA-23.4, FA-3, FA-5, RD-97, RD-98)

#### Scenario: CA-23.4 Seleccionar postulación posterior que cabe
- **GIVEN** 1 cupo restante, presupuesto restante de 800,00, siguiente postulación de 1.000,00 y una posterior en lista de espera de 700,00
- **WHEN** la Jefatura elige la de 700,00 con justificación
- **THEN** la de 700,00 queda en `DentroDelCorte`, la de 1.000,00 queda primera en `ListaDeEspera` y se actualiza `LineaDeCorte`

#### Scenario: FA-1 Dejar el cupo sin asignar con justificación
- **GIVEN** un caso de `PresupuestoInsuficiente`
- **WHEN** el decisor elige dejar el cupo sin asignar con una justificación no vacía
- **THEN** el caso queda resuelto sin agregar seleccionados y la postulación que no cupo queda primera en `ListaDeEspera`

#### Scenario: FA-5 Selección posterior excede el presupuesto restante
- **GIVEN** un presupuesto restante de 800,00 y una postulación posterior de 900,00
- **WHEN** el decisor intenta seleccionarla para resolver el caso
- **THEN** el sistema la rechaza indicando el presupuesto restante disponible

### Requirement: Autorización de Coordinador o Jefatura y conflicto de interés
Solo el Coordinador responsable del programa o el miembro activo designado como Jefatura del comité del programa, con JWT y verificación en dos pasos (`amr: otp`), MUST poder resolver casos límite. Un miembro del comité sin jefatura MUST recibir acceso denegado; si el decisor tiene conflicto con algún postulante involucrado o seleccionado MUST rechazarse. (RN-02, RF-37, CA-23.5, FA-4, RD-99, RD-100)

#### Scenario: CA-23.5 Jefatura del comité habilitada
- **GIVEN** un miembro activo designado como Jefatura del comité del programa autenticado con `amr: otp` y sin conflictos
- **WHEN** resuelve un caso límite del ciclo
- **THEN** la decisión se acepta y queda registrada con el rol `JefaturaDelComite`

#### Scenario: CA-23.5 Miembro del comité sin jefatura denegado
- **GIVEN** un miembro del comité que no es la Jefatura designada
- **WHEN** intenta consultar o resolver un caso límite
- **THEN** el servidor le niega el acceso (403) y el caso permanece sin cambios

#### Scenario: FA-4 Conflicto con uno de los involucrados
- **GIVEN** el Coordinador responsable (con conflicto en Área 7) o la Jefatura (con conflicto declarado en el ciclo) respecto a un postulante del caso
- **WHEN** intenta resolver el caso límite
- **THEN** el servidor rechaza la decisión (403) permitiendo que decida el otro rol sin conflicto

### Requirement: Inmutabilidad, concurrencia y bitácora de CasoLimiteResuelto
Solo un caso límite pendiente de un ranking `Preliminar` MUST poder resolverse. Dos resoluciones simultáneas MUST serializarse por ciclo con `FOR UPDATE` (RD-101). Toda resolución exitosa MUST quedar en la bitácora inmutable como `CasoLimiteResuelto` con tipo, decisor, rol, involucradas, seleccionadas y justificaciones en la misma transacción, sin emitir notificaciones; un rechazo MUST NOT dejar registro. (RN-03, RF-35, CA-23.6)

#### Scenario: CA-23.6 Bitácora completa sin notificaciones
- **GIVEN** una resolución válida de un caso límite
- **WHEN** se confirma la operación
- **THEN** la bitácora registra `CasoLimiteResuelto` con tipo, decisor, rol, involucradas, seleccionadas y justificaciones en la misma transacción
- **AND** no se envía ninguna notificación a postulantes ni comité

#### Scenario: Ranking Emitido o caso ya resuelto
- **GIVEN** un caso límite ya resuelto o perteneciente a un ranking `Emitido`
- **WHEN** el decisor intenta resolverlo nuevamente
- **THEN** el sistema lo rechaza sin modificar posiciones ni bitácora

#### Scenario: Resolución simultánea serializada
- **GIVEN** el Coordinador y la Jefatura resolviendo simultáneamente el mismo caso límite
- **WHEN** ambas solicitudes se ejecutan en paralelo
- **THEN** solo una resuelve el caso y la otra es rechazada por caso ya resuelto o concurrencia

#### Scenario: Rechazo sin rastro en bitácora
- **GIVEN** una solicitud rechazada por justificación vacía o conflicto de interés
- **WHEN** termina la operación
- **THEN** no se registra `CasoLimiteResuelto` en la bitácora

## MODIFIED Requirements

### Requirement: Concurrencia, bitácora y acceso del ranking
Solo el Coordinador responsable del programa o, en consulta y casos límite, la Jefatura activa del comité con `amr: otp` MUST acceder al ranking del ciclo; ciclos de otro programa MUST responder 404. Consolidación, emisión y resolución de casos límite MUST consultar puertos externos fuera del bloqueo y serializarse con `FOR UPDATE` sobre el ciclo. Toda operación exitosa MUST ir a la bitácora; los rechazos MUST NOT dejar registro. (RF-35, RF-37, RN-03, RD-46, RD-86, RD-99, RD-101)

#### Scenario: Coordinador de otro programa o sin 2FA
- **GIVEN** un Coordinador que no tiene a cargo el programa o un Coordinador sin verificación en dos pasos
- **WHEN** intenta consolidar, consultar o emitir el ranking
- **THEN** el servidor niega el acceso (403) y no modifica el ranking

#### Scenario: Miembro del comité no accede al ranking del Coordinador
- **GIVEN** un Miembro del comité evaluador autenticado sin jefatura (o cualquier miembro intentando consolidar o emitir)
- **WHEN** intenta consultar, consolidar, emitir o resolver casos límite del ranking
- **THEN** el servidor niega el acceso (403)

#### Scenario: Jefatura activa del comité consulta el ranking Preliminar
- **GIVEN** un miembro activo designado como Jefatura del comité autenticado con `amr: otp`
- **WHEN** consulta `GET /ranking` del ciclo de su programa
- **THEN** recibe el ranking con sus posiciones y casos límite pendientes, pero no puede consolidar ni emitir

#### Scenario: Bitácora atómica de emisión y rechazo limpio
- **GIVEN** un ranking Preliminar con una discrepancia sin resolver
- **WHEN** el Coordinador intenta emitirlo
- **THEN** no se registra ningún evento en la bitácora
