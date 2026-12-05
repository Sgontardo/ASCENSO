# Delta Spec — `web-frontend` (Flujo 3 del Área 2: Ranking, Discrepancias, Casos Límite y Lista de Espera)

## ADDED Requirements

### Requirement: Acceso dual de Coordinador y Jefatura del comité al ranking con 2FA (HU-20, HU-23)
La ruta `/evaluacion/ranking` MUST admitir con verificación en dos pasos (`2FA`) tanto al `Coordinador` responsable (con acceso completo) como al `MiembroDelComite` con `esJefaturaDelComite` activa (limitado a consultar el ranking y resolver casos límite), denegando en `403` a miembros sin jefatura, usuarios sin 2FA y otros roles; `/evaluacion/lista-de-espera` MUST restringirse a `Coordinador` con 2FA. (RF-09, RF-10, RF-37, CA-23.5, RD-99, RD-107)

#### Scenario: Coordinador con 2FA accede a /evaluacion/ranking sin requerir esJefaturaDelComite
- **GIVEN** un usuario autenticado con rol `Coordinador`, `esJefaturaDelComite: false` y `conSegundoFactor: true`
- **WHEN** abre `/evaluacion/ranking` con `?programaId=&cicloId=` válidos
- **THEN** visualiza el ranking con la barra de navegación del Coordinador y acciones de consolidar, resolver discrepancias, resolver casos límite, emitir y navegar a lista de espera

#### Scenario: CA-23.5 y RD-99 Jefatura activa del comité accede en modo acotado
- **GIVEN** un usuario autenticado con rol `MiembroDelComite` (sin `Coordinador`), `esJefaturaDelComite: true` y `conSegundoFactor: true`
- **WHEN** abre `/evaluacion/ranking`
- **THEN** visualiza el selector de contexto de Jefatura, consulta `GET /ranking` y puede abrir y resolver casos límite
- **AND** la interfaz no muestra botones para consolidar, recalcular, resolver discrepancias o emitir ni enlaces exclusivos del Coordinador (`/evaluacion/comite`, `/evaluacion/rubrica`, `/evaluacion/asignaciones`, `/evaluacion/revision`, `/evaluacion/lista-de-espera`)

#### Scenario: Miembro sin Jefatura, usuario sin 2FA o rol no autorizado en /evaluacion/ranking y /evaluacion/lista-de-espera
- **GIVEN** un `MiembroDelComite` con `esJefaturaDelComite: false`, un `Postulante` o `Direccion`, o cualquier usuario con `conSegundoFactor: false` en `/evaluacion/ranking`, o una `JefaturaDelComite` sin rol `Coordinador` en `/evaluacion/lista-de-espera`
- **WHEN** `GuardiaDeRuta` y el componente de ruta evalúan la sesión
- **THEN** muestran `403 Acceso denegado` (con aviso 2FA si falta `conSegundoFactor`) sin disparar peticiones al backend

### Requirement: Pantalla de consolidación, línea de corte y emisión del ranking (HU-20, HU-21)
`/evaluacion/ranking` MUST permitir al Coordinador consolidar evaluaciones cuando la revisión cerró, mostrar posiciones, puntaje consolidado, monto estimado, ubicación, separador visual de línea de corte, alertas y marcas `EnDiscrepancia`, recalcular mientras esté `Preliminar`, bloquear la emisión ante discrepancias o empates pendientes y emitir con fecha de vigencia futura. (RF-09, HU-20, HU-21, RD-80 a RD-90)

#### Scenario: Sin ranking consolidado (404) y manejo de revisión abierta (FA-1)
- **GIVEN** un Coordinador en `/evaluacion/ranking` cuyo ciclo devuelve `404` (`Ranking.NoEncontrado`)
- **WHEN** intenta ejecutar `"Consolidar evaluaciones"` (`POST /ranking/consolidacion`) con la revisión aún abierta
- **THEN** ante `422` (`Ranking.RevisionNoCerrada`) muestra el mensaje de error junto a un enlace directo hacia `/evaluacion/revision`
- **AND** si responde `200`, renderiza el `RankingDto` resultante

#### Scenario: CA-20.1 a CA-20.4, CA-20.6 y FA-5 Visualización de posiciones, línea de corte y sin cupo/presupuesto
- **GIVEN** un `RankingDto` devuelto por `GET /ranking`
- **WHEN** se renderiza `PanelRanking`
- **THEN** muestra KPIs de cupo usado/restante y presupuesto usado/restante, la tabla ordenada por `posicion` con puntaje consolidado (`formatearPuntaje`), monto estimado (`formatearMoneda`) y ubicación (`DentroDelCorte`, `ListaDeEspera`, `BajoPuntajeMinimo`)
- **AND** aplica separador visual de línea de corte en `Tabla` (`estadoDeFila: "corte"`) sobre la primera fila posterior a `lineaDeCorte.ultimaPosicionDentro`
- **AND** si `alerta` está informada (p. ej. sin cupo o presupuesto disponible), la muestra en una `Alerta` destacada

#### Scenario: CA-21.1, CA-21.2, CA-21.5 y FA-6 Marcas de discrepancia y recálculo Preliminar
- **GIVEN** un ranking en estado `Preliminar` con posiciones donde una tiene `enDiscrepancia === true` y `discrepancia > 0`, otra tiene `discrepanciaResuelta === true` y otra no supera el umbral
- **WHEN** se muestra la tabla
- **THEN** resalta únicamente la fila con `enDiscrepancia === true` mostrando la insignia `"En discrepancia"` y su diferencia, aclarando que la postulación sigue `En evaluación`, y ofrece al Coordinador `"Resolver discrepancia"` y `"Recalcular consolidación"`

#### Scenario: CA-20.5, FA-2 y FA-3 Bloqueo y confirmación de emisión definitiva del ranking
- **GIVEN** un ranking `Preliminar`
- **WHEN** `puedeEmitirse === false` (existen discrepancias sin resolver o `Empate` sin resolver) vs. cuando `puedeEmitirse === true` (incluso existiendo `PresupuestoInsuficiente` sin resolver)
- **THEN** con `puedeEmitirse === false`, deshabilita `"Emitir ranking definitivo"` listando los bloqueos pendientes
- **AND** con `puedeEmitirse === true`, al abrir `ModalEmisionRanking`, exige una `vigenciaListaDeEspera` (`DateOnly`) estrictamente posterior a hoy (`RD-85`), advierte que la emisión es irreversible y rechazará las postulaciones `BajoPuntajeMinimo`, envía `POST /ranking/emision` y tras `200` pasa el ranking a `Emitido` mostrando el resumen (`seleccionadas`, `enListaDeEspera`, `rechazadasPorMinimo`) y enlace a `/evaluacion/lista-de-espera`

#### Scenario: CA-20.7 Ranking Emitido inmutable
- **GIVEN** un ranking con `estado === "Emitido"`
- **WHEN** se renderiza `/evaluacion/ranking`
- **THEN** muestra fecha de emisión y vigencia de lista de espera, y deshabilita u oculta las acciones de recalcular, resolver discrepancias, resolver casos límite y volver a emitir

### Requirement: Resolución de discrepancias por evaluación adicional o decisión justificada (HU-22)
Desde `/evaluacion/ranking`, el Coordinador MUST poder consultar el detalle de una postulación con `enDiscrepancia === true` en solo lectura de las evaluaciones enviadas y resolverla solicitando una evaluación adicional con fecha límite futura o confirmando el consolidado con justificación obligatoria, bloqueando ambas vías mientras exista una adicional vigente. (RF-09, HU-22, RN-02, RD-91 a RD-95)

#### Scenario: Consulta en solo lectura de evaluaciones y prohibición de modificar o excluir (CA-22.4, FA-5)
- **GIVEN** el Coordinador abre `"Resolver discrepancia"` de una postulación marcada
- **WHEN** `GET .../discrepancia` responde `200` (`DiscrepanciaDto`)
- **THEN** muestra el puntaje consolidado, la diferencia y umbral, y todas las evaluaciones `Enviadas` (evaluador, puntaje, notas y comentarios) en estricta solo lectura sin controles para editar ni excluir evaluaciones

#### Scenario: CA-22.1 y RD-91 Solicitud de evaluación adicional y bloqueo mutuo mientras esté vigente (RD-93)
- **GIVEN** una discrepancia con `acciones.pedirEvaluacionAdicional === true` y al menos un elemento en `miembrosElegibles`
- **WHEN** el Coordinador selecciona un evaluador elegible e ingresa una fecha límite anterior o igual al momento actual
- **THEN** bloquea el envío indicando que la fecha límite debe ser futura
- **AND** con fecha futura envía `POST .../evaluaciones-adicionales` y recarga el detalle y ranking
- **AND** si `evaluacionAdicionalVigenteId` no es nulo, muestra `fechaLimiteAdicionalVigente` e inhabilita solicitar otra adicional o confirmar puntaje (`RD-93`)

#### Scenario: FA-3 Sin miembros elegibles ofrece incorporar miembro mediante HU-14 o decisión justificada
- **GIVEN** un `DiscrepanciaDto` con `miembrosElegibles` vacío y `acciones.incorporarMiembro === true`
- **WHEN** se muestra `ModalResolucionDiscrepancia`
- **THEN** deshabilita la solicitud adicional, explica que no hay miembros elegibles disponibles, incluye un enlace hacia `/evaluacion/comite?programaId=...&cicloId=...` y mantiene habilitada la confirmación justificada del puntaje

#### Scenario: CA-22.2, CA-22.3, FA-1 y FA-2 Confirmación justificada del puntaje consolidado
- **GIVEN** el Coordinador elige confirmar el puntaje consolidado (`acciones.confirmarPuntaje === true`)
- **WHEN** deja la justificación vacía o de solo espacios (`"   "`) o supera 1000 caracteres
- **THEN** bloquea el envío pidiendo justificar la decisión sin llamar a la API
- **AND** con justificación válida confirma en `POST .../confirmacion-puntaje`, informa el resultado, cierra el modal y recarga el ranking mostrando la marca resuelta

#### Scenario: Coordinador con conflicto (403) o modificación concurrente (409)
- **GIVEN** una respuesta `403` por conflicto del Coordinador con el postulante o `409` por resolución simultánea
- **WHEN** consulta o resuelve una discrepancia
- **THEN** muestra `Alerta` con `error.mensaje` sin exponer evaluaciones en `403`, y ofrece recargar el ranking tras `409`

### Requirement: Resolución de empates y casos límite por presupuesto insuficiente (HU-23)
En `/evaluacion/ranking`, el Coordinador o la Jefatura del comité sin conflictos MUST poder inspeccionar cada caso límite del ranking `Preliminar`, resolver `Empate` eligiendo exactamente `N` postulaciones con justificación individual y orden explícito para la lista de espera, o resolver `PresupuestoInsuficiente` eligiendo candidatas que quepan o dejando el cupo sin asignar con justificación. (RF-10, HU-23, CA-23.1 a CA-23.6, FA-1 a FA-5, RD-96 a RD-101)

#### Scenario: Consulta del caso límite y aviso por conflicto de interés del decisor (FA-4, RD-100)
- **GIVEN** un caso límite en el ranking `Preliminar`
- **WHEN** el decisor abre el caso y `GET .../casos-limite/{casoLimiteId}` responde `200` vs. `403`
- **THEN** con `200` muestra cada postulación involucrada (puntaje consolidado, monto estimado, si cabe en presupuesto restante y evaluaciones `Enviadas` con comentarios), `cuposEnDisputa` o `presupuestoRestante` y `candidatasQueCaben`
- **AND** con `403` muestra una `Alerta` indicando que tiene conflicto de interés con un involucrado y debe decidir el otro rol autorizado (Coordinador o Jefatura), sin mostrar datos del caso

#### Scenario: CA-23.1 a CA-23.3, FA-2, FA-3 y FA-5 Validación y resolución de Empate en la línea de corte
- **GIVEN** un caso límite de tipo `Empate` con `M` postulaciones y `cuposEnDisputa = N`
- **WHEN** el decisor intenta confirmar con cantidad de seleccionadas distinta de `N`, con alguna justificación vacía o de solo espacios, o con suma de montos superior a `presupuestoRestante`
- **THEN** bloquea el envío indicando cantidad exacta `N`, presupuesto restante disponible o el mensaje exacto `"Es obligatorio justificar la decisión final"`
- **AND** permite definir el orden explícito (`Subir` / `Bajar`) de las no seleccionadas para `ordenListaDeEspera`, envía `POST .../casos-limite/{casoLimiteId}/resolucion` con `{ seleccionadas, ordenListaDeEspera, justificacionGeneral: null }` y actualiza el ranking con la respuesta `200`

#### Scenario: CA-23.4, FA-1, FA-3 y FA-5 Resolución de PresupuestoInsuficiente
- **GIVEN** un caso límite de tipo `PresupuestoInsuficiente` con `presupuestoRestante` disponible y `candidatasQueCaben`
- **WHEN** el decisor elige dejar el cupo sin asignar (`seleccionadas: []`) o seleccionar una o más `candidatasQueCaben` dentro de `cupoRestante` y `presupuestoRestante`
- **THEN** exige justificación no vacía (`"Es obligatorio justificar la decisión final"`, máx. 1000 caracteres) para dejar sin asignar (`justificacionGeneral`) o por cada postulación seleccionada
- **AND** envía `POST .../casos-limite/{casoLimiteId}/resolucion` y actualiza el ranking y la línea de corte con el `RankingDto` retornado

#### Scenario: CA-23.6 y RD-101 Visualización de resolución ya registrada y concurrencia Coordinador vs Jefatura
- **GIVEN** un caso límite con `resuelto === true` (o ranking `Emitido`) o una respuesta `409`/`422` por resolución simultánea
- **WHEN** se consulta el detalle o se envía la resolución
- **THEN** cuando ya está resuelto muestra decisor, rol (`Coordinador` o `JefaturaDelComite`), fecha, seleccionadas y justificaciones en estricta solo lectura
- **AND** ante `409`/`422` muestra `Alerta` con `error.mensaje` y recarga el ranking

### Requirement: Pantalla de consulta de lista de espera y cierre por vencimiento (HU-24, HU-25)
`/evaluacion/lista-de-espera` MUST mostrar al Coordinador responsable con 2FA la fecha de vigencia y el estado de la lista (`Vigente`, `Vencida` o `Cerrada`), listar en orden de posición las entradas `EnEspera` y `Propuesta` sin autoasignar oferta, separar las `Llamadas` preservadas y mostrar las `Rechazadas` tras el cierre automático al vencimiento. (RF-10, HU-24, HU-25, CA-24.3 a CA-24.6, CA-25.1 a CA-25.4, RD-102 a RD-112)

#### Scenario: FA-4 (HU-24), CA-24.3 y CA-24.5 Consulta de lista vigente con entradas EnEspera y Propuesta
- **GIVEN** un Coordinador con 2FA en `/evaluacion/lista-de-espera` y una lista con `estado === "Vigente"`
- **WHEN** `GET .../lista-de-espera` devuelve entradas `EnEspera` y al menos una entrada en `Propuesta`
- **THEN** muestra `vigenciaHasta`, insignia `"Vigente"`, KPIs de pendientes, llamadas y rechazadas, y la tabla ordenada por `posicion` con nombre del postulante, puntaje consolidado, monto estimado y estado
- **AND** en las entradas `Propuesta` muestra `propuestaEn` y `montoLiberadoPropuesta` e informa que la emisión de oferta o decisión corresponde al Coordinador en Área 3 sin autoasignación automática

#### Scenario: CA-24.6, CA-25.1, CA-25.3 y CA-25.4 Lista cerrada o vencida con Llamadas intactas y Rechazadas
- **GIVEN** una lista devuelta con `estado === "Cerrada"` o `"Vencida"`, entradas en `llamadas` y entradas en `rechazadas`
- **WHEN** se renderiza `ConsultaListaDeEspera`
- **THEN** muestra la insignia `"Cerrada"` (o `"Vencida"`) y una `Alerta` indicando que la lista cerró al vencer su vigencia y no admite nuevas propuestas
- **AND** muestra en sección aparte las entradas `Llamadas` preservadas intactas y en otra sección las entradas `Rechazadas` indicando el motivo `"No otorgada por falta de cupo o presupuesto"`

#### Scenario: FA-1 (HU-25) y 404 Lista de espera no conformada aún
- **GIVEN** una lista cerrada sin rechazadas (`rechazadas: []`) o un ciclo donde `GET .../lista-de-espera` responde `404` (`ListaDeEspera.NoEncontrado`)
- **WHEN** se renderiza `/evaluacion/lista-de-espera`
- **THEN** con lista cerrada vacía muestra `EstadoVacio` indicando que no hubo postulaciones rechazadas al cierre
- **AND** ante `404` muestra `EstadoVacio` informando que el ciclo aún no tiene lista de espera conformada junto a un enlace hacia `/evaluacion/ranking?programaId=...&cicloId=...`
