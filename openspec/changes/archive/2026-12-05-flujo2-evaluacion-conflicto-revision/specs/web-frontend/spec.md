# Delta Spec — `web-frontend` (Flujo 2 del Área 2: Conflicto de Interés, Evaluación y Cierre de Revisión)

## ADDED Requirements

### Requirement: Seguridad 2FA y navegación integrada del Flujo 2 de Evaluación
Las rutas `/evaluacion/mis-evaluaciones` y `/evaluacion/mis-evaluaciones/[evaluacionId]` MUST exigir rol `MiembroDelComite` con 2FA (`requiereSegundoFactor`), `/evaluacion` MUST habilitar el acceso real al evaluador con 2FA sin llamadas de Coordinador, y `/evaluacion/revision` MUST protegerse para `Coordinador` con 2FA desde la barra del módulo conservando `?programaId=&cicloId=`. (RF-06, RF-08, RF-37)

#### Scenario: MiembroDelComite con 2FA accede a su entrada real en /evaluacion
- **GIVEN** un usuario autenticado con rol `MiembroDelComite` (sin rol `Coordinador`) y `conSegundoFactor: true`
- **WHEN** abre `/evaluacion` o `/evaluacion/mis-evaluaciones`
- **THEN** visualiza su bandeja de evaluaciones pendientes (`BandejaDelEvaluador`) o enlace directo a `/evaluacion/mis-evaluaciones` sin aviso de *"Próximamente"* ni controles de Coordinador
- **AND** no se disparan peticiones a los endpoints exclusivos de `CoordinadorDelPrograma`

#### Scenario: Evaluador sin 2FA bloqueado antes de consultar la API
- **GIVEN** un usuario con rol `MiembroDelComite` y `conSegundoFactor: false`
- **WHEN** intenta abrir `/evaluacion`, `/evaluacion/mis-evaluaciones` o `/evaluacion/mis-evaluaciones/{evaluacionId}`
- **THEN** recibe la vista `403 Acceso denegado` con el aviso de verificación en dos pasos (`2FA`)
- **AND** no se renderiza el contenido ni se invoca `GET /api/evaluacion/mis-evaluaciones`

#### Scenario: Separación estricta de rutas entre Evaluador y Coordinador
- **GIVEN** un usuario `Coordinador` sin rol `MiembroDelComite` o un `MiembroDelComite` sin rol `Coordinador`
- **WHEN** el `Coordinador` intenta abrir `/evaluacion/mis-evaluaciones` o `/evaluacion/mis-evaluaciones/{evaluacionId}`, o el `MiembroDelComite` intenta abrir `/evaluacion/revision`
- **THEN** `GuardiaDeRuta` muestra `403 Acceso denegado` sin ejecutar llamadas HTTP al backend

#### Scenario: Coordinador navega a Seguimiento y cierre de revisión conservando contexto
- **GIVEN** un usuario `Coordinador` con `conSegundoFactor: true` en `/evaluacion`, `/evaluacion/comite`, `/evaluacion/rubrica`, `/evaluacion/asignaciones` o `/evaluacion/revision`
- **WHEN** inspecciona `NavegacionFlujo1`
- **THEN** dispone del acceso `"Revisión"` apuntando a `/evaluacion/revision?programaId=...&cicloId=...` con `aria-current="page"` cuando está activo

### Requirement: Bandeja del evaluador y declaración obligatoria de conflicto de interés (HU-17)
La bandeja `/evaluacion/mis-evaluaciones` MUST listar solo evaluaciones no anuladas del evaluador distinguiendo ordinarias y adicionales, y `/evaluacion/mis-evaluaciones/[evaluacionId]` MUST exigir declarar conflicto o ausencia de conflicto antes de consultar el expediente, permitiendo anulación irreversible por conflicto incluso en borrador o enviada con revisión abierta. (RF-06, HU-17, RN-02, RN-03, RD-56 a RD-62, RD-91)

#### Scenario: RD-60 y RD-91 Visualización de bandeja multi-programa y evaluación adicional
- **GIVEN** un evaluador con evaluaciones no anuladas en distintos programas, incluyendo una ordinaria (`esAdicional: false`) y una evaluación adicional de HU-22 (`esAdicional: true`, `revisionCerrada: true`, `puedeActuar: true`)
- **WHEN** `GET /api/evaluacion/mis-evaluaciones` responde `200`
- **THEN** la bandeja muestra nombre del postulante, universidad, carrera, estado (`Asignada`, `EnBorrador`, `Enviada`), estado de declaración (`Pendiente` o `SinConflicto`) y acceso a `/evaluacion/mis-evaluaciones/{evaluacionId}`
- **AND** para la evaluación adicional muestra el distintivo `"Evaluación adicional"` y `fechaLimiteAdicional` en lugar de `fechaLimiteDeRevision`

#### Scenario: CA-17.1 Bloqueo previo del expediente mientras la declaración está Pendiente
- **GIVEN** una evaluación con `declaracion === "Pendiente"` y `puedeVerExpediente === false`
- **WHEN** el evaluador abre `/evaluacion/mis-evaluaciones/{evaluacionId}`
- **THEN** ve únicamente nombre del postulante, universidad, carrera, estado, fecha límite y la puerta de declaración de conflicto
- **AND** la interfaz MUST NOT invocar `GET /api/evaluacion/mis-evaluaciones/{evaluacionId}/expediente` ni renderizar documentos ni rúbrica

#### Scenario: CA-17.2 y RD-57 Declaración sin conflicto desbloquea el expediente y la rúbrica
- **GIVEN** una evaluación con `declaracion === "Pendiente"` y `puedeActuar === true`
- **WHEN** el evaluador confirma `"No tengo conflicto de interés con este postulante"`
- **THEN** envía `POST /api/evaluacion/mis-evaluaciones/{evaluacionId}/declaracion-sin-conflicto` sin cuerpo
- **AND** al recibir `200` con `puedeVerExpediente: true`, consulta `GET .../expediente` y muestra los datos, documentos, rúbrica y notas propias

#### Scenario: CA-17.3, FA-1, FA-3, RD-58 y RD-59 Declaración con conflicto exige causa, explicación y confirmación irreversible
- **GIVEN** el formulario de declaración con conflicto de interés visible (previo al expediente o como conflicto tardío)
- **WHEN** el evaluador elige una causa (`Parentesco`, `RelacionAcademica`, `RelacionLaboral`, `RelacionPersonal` u `Otra`) con explicación vacía o de solo espacios (`"   "`) o superior a 1000 caracteres
- **THEN** la interfaz bloquea el envío pidiendo explicar el conflicto sin llamar a la API
- **AND** cuando ingresa una explicación válida y confirma en el `Modal` irreversible (que advierte la anulación definitiva y prohibición de ver el expediente), envía `POST .../declaracion-de-conflicto` con `{ causa, explicacion }`, informa que la evaluación fue anulada y retirada de su bandeja, sin consultar el expediente

#### Scenario: CA-17.4 y FA-2 Conflicto declarado después de abrir el expediente (EnBorrador o Enviada)
- **GIVEN** una evaluación en estado `EnBorrador` o `Enviada` con `puedeVerExpediente === true` y `puedeActuar === true`
- **WHEN** el evaluador pulsa `"Declarar conflicto de interés"`, indica causa y explicación válidas y confirma en el `Modal` irreversible
- **THEN** envía `POST .../declaracion-de-conflicto`
- **AND** la vista actualiza el estado a `Anulada`, oculta el expediente y la rúbrica y ofrece volver a `/evaluacion/mis-evaluaciones`

#### Scenario: FA-5, RD-56 y RD-91 Revisión cerrada, adicional vencida o evaluación ajena/inexistente
- **GIVEN** una evaluación ordinaria con `revisionCerrada === true` y `puedeActuar === false`, una adicional vencida o una respuesta `404` de `GET /api/evaluacion/mis-evaluaciones/{evaluacionId}`
- **WHEN** el evaluador intenta acceder o declarar
- **THEN** con revisión cerrada ordinaria oculta/deshabilita las acciones de declaración e informa que la revisión terminó y debe informar al Coordinador por mensajería
- **AND** ante `404` muestra el aviso controlado de evaluación no encontrada sin revelar existencia de evaluaciones ajenas

### Requirement: Expediente, rúbrica, borrador y envío de evaluación (HU-18)
Tras declarar sin conflicto, `/evaluacion/mis-evaluaciones/[evaluacionId]` MUST mostrar el expediente, la rúbrica y solo las notas propias del evaluador, permitir guardar borradores parciales, validar completitud, rangos `[minimo, maximo]` con 2 decimales y comentarios de hasta 2000 caracteres, calcular el puntaje estimado y confirmar el envío definitivo inmodificable. (RF-08, HU-18, RN-08, RD-63 a RD-70)

#### Scenario: CA-18.4, RD-69 y seguridad en enlaces del expediente
- **GIVEN** una evaluación con `puedeVerExpediente === true`
- **WHEN** `GET .../expediente` devuelve `ExpedienteParaEvaluarDto`
- **THEN** la pantalla muestra los datos clave-valor del expediente, los documentos soportando únicamente enlaces seguros (`https:`, `http:` o ruta `/`), los criterios de la rúbrica con rango y peso, y únicamente las notas propias del evaluador sin puntuaciones de otros miembros

#### Scenario: FA-1 y RD-65 Guardado de borrador parcial válido y recuperación
- **GIVEN** una evaluación en `Asignada` o `EnBorrador` con `puedeActuar === true`
- **WHEN** el evaluador ingresa la puntuación de un criterio sin comentario (o solo comentario en otro) y pulsa `"Guardar borrador"`
- **THEN** envía `PUT /api/evaluacion/mis-evaluaciones/{evaluacionId}/borrador` con `{ notas }`
- **AND** al recibir `200`, actualiza el estado a `EnBorrador` mostrando la marca temporal `borradorGuardadoEn`

#### Scenario: CA-18.2, CA-18.3, FA-2 y FA-3 Validación local de completitud, rango, decimales y longitud
- **GIVEN** el formulario de evaluación editable con criterios de la rúbrica
- **WHEN** el evaluador ingresa una puntuación fuera de `[minimo, maximo]`, con más de 2 decimales o un comentario superior a 2000 caracteres e intenta guardar borrador o enviar, o intenta enviar dejando algún criterio sin puntuación o sin comentario no vacío
- **THEN** para envíos incompletos muestra el mensaje `"Debe puntuar y comentar todos los criterios antes de enviar"` señalando los criterios faltantes
- **AND** para valores fuera de rango indica el rango permitido `[minimo, maximo]` del criterio sin disparar peticiones HTTP inválidas

#### Scenario: CA-18.1 y FA-5 Cálculo de puntaje estimado y envío definitivo protegido contra doble envío
- **GIVEN** todos los criterios puntuados dentro de su rango y con comentarios no vacíos
- **WHEN** el evaluador revisa el puntaje estimado (calculado a 2 decimales como la suma de `(puntuacion - minimo) / (maximo - minimo) * peso`), pulsa `"Enviar evaluación"` y confirma en el `Modal` irreversible
- **THEN** el botón entra en estado de carga deshabilitado para evitar envíos simultáneos y envía `POST /api/evaluacion/mis-evaluaciones/{evaluacionId}/envio`
- **AND** al recibir `200`, cambia a solo lectura con insignia `Enviada`, muestra el puntaje oficial y `enviadaEn`

#### Scenario: CA-18.5, FA-4 y FA-6 Modo solo lectura y errores 422 / 409 del servidor
- **GIVEN** una evaluación en estado `Enviada`, con `puedeActuar === false` (revisión cerrada o adicional vencida) o que devuelve `422`/`409` al guardar o enviar (p. ej. `Evaluacion.Anulada` o `Evaluacion.YaEnviada`)
- **WHEN** se renderiza o responde la pantalla
- **THEN** en estado `Enviada` o bloqueado (`!puedeActuar`), los controles de notas quedan en solo lectura sin botones de borrador ni envío
- **AND** ante `ErrorDeApi` muestra `Alerta` con `error.mensaje` preservando lo digitado para corrección o recarga

### Requirement: Seguimiento de avance y cierre del periodo de revisión (HU-19)
La ruta `/evaluacion/revision` MUST mostrar al Coordinador responsable con 2FA el avance de revisión por postulación sin puntuaciones mientras el período siga abierto, advertir si la fecha límite venció sin cerrarse, bloquear el cierre si existen pendientes o postulaciones bajo el mínimo, permitir el cierre definitivo tras confirmar y mostrar las evaluaciones enviadas tras cerrar. (RF-08, HU-19, RD-71 a RD-79)

#### Scenario: CA-19.6 y RD-76 Avance por postulación sin puntuaciones mientras la revisión está abierta
- **GIVEN** un Coordinador responsable con 2FA en `/evaluacion/revision` y `revisionCerrada === false`
- **WHEN** `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/revision` devuelve `AvanceDeRevisionDto`
- **THEN** muestra el estado del período (`NoIniciado` o `Abierto`), la fecha límite de revisión (con alerta visible si ya venció y sigue `Abierto`, `FA-3`), el total de `pendientes` y la tabla por postulación con `asignadas`, `enBorrador`, `enviadas`, `anuladas`, `minimo`, `evaluadoresPendientes` y etiquetas `Requiere reasignación` o `Sin evaluaciones asignadas` enlazadas a `/evaluacion/asignaciones`
- **AND** no renderiza puntajes, puntuaciones ni comentarios de ninguna evaluación

#### Scenario: CA-19.2, FA-1, FA-2 y RD-74 Bloqueos del botón de cierre cuando el ciclo no puede cerrarse
- **GIVEN** un avance donde `puedeCerrarse === false` (porque `estadoPeriodo !== "Abierto"`, `pendientes > 0` o alguna postulación tiene `requiereReasignacion === true` o `sinEvaluaciones === true`)
- **WHEN** se renderiza `/evaluacion/revision`
- **THEN** el botón `"Cerrar periodo de revisión"` permanece deshabilitado
- **AND** si `pendientes > 0` muestra explícitamente `"Existen {N} evaluaciones pendientes de envío"` junto a las postulaciones y evaluadores pendientes; si hay postulaciones bajo mínimo indica las que requieren reasignación o no tienen evaluaciones

#### Scenario: CA-19.1 y RD-77 Cierre definitivo del período con confirmación y manejo 409 / 422
- **GIVEN** un avance con `puedeCerrarse === true`
- **WHEN** el Coordinador pulsa `"Cerrar periodo de revisión"` y confirma en el `Modal` irreversible
- **THEN** envía `POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/revision/cierre` sin cuerpo
- **AND** al recibir `200` (`PeriodoCerradoDto`), informa el cierre y cantidad de evaluadores notificados, y recarga el avance mostrando `revisionCerrada: true`
- **AND** ante `409` o `422` muestra `Alerta` con `error.mensaje` y botón `"Recargar avance"`

#### Scenario: HU-19 paso 8 Visualización de evaluaciones enviadas tras cerrar el período
- **GIVEN** un avance donde `revisionCerrada === true` y las postulaciones incluyen `evaluaciones` enviadas no nulas
- **WHEN** el Coordinador inspecciona una postulación
- **THEN** puede desplegar sus evaluaciones `Enviadas` mostrando evaluador, puntaje calculado, puntuaciones por criterio y comentarios, junto a un acceso directo a `/evaluacion/ranking?programaId=...&cicloId=...`

### Requirement: Visibilidad cruzada de puntuaciones tras el cierre de revisión (HU-19)
Con el período de revisión cerrado, `/evaluacion/mis-evaluaciones/[evaluacionId]` MUST habilitar al evaluador ordinario cuya evaluación esté `Enviada` la consulta de las demás evaluaciones enviadas del comité, manteniendo oculta e ininvocable dicha consulta mientras la revisión esté abierta o cuando la evaluación sea adicional de HU-22. (RN-08, HU-19, CA-19.3, CA-19.4, CA-22.5, RD-75)

#### Scenario: CA-19.3 Consulta de puntuaciones del comité por evaluador ordinario tras cierre
- **GIVEN** una evaluación en `/evaluacion/mis-evaluaciones/{evaluacionId}` con `estado === "Enviada"`, `revisionCerrada === true` y `esAdicional === false`
- **WHEN** el evaluador pulsa `"Ver puntuaciones del comité"`
- **THEN** consulta `GET /api/evaluacion/mis-evaluaciones/{evaluacionId}/puntuaciones-del-comite`
- **AND** renderiza cada evaluación `Enviada` con nombre del evaluador, distintivo `"Tu evaluación"` cuando `esPropia === true`, puntaje calculado y el detalle de puntuación y comentario por criterio

#### Scenario: RN-08 y CA-22.5 Prohibición de consulta cruzada en revisión abierta o evaluación adicional
- **GIVEN** una evaluación con `revisionCerrada === false`, o con `estado !== "Enviada"`, o marcada como `esAdicional === true` (evaluación adicional de HU-22, incluso `Enviada`)
- **WHEN** se renderiza `/evaluacion/mis-evaluaciones/{evaluacionId}`
- **THEN** la interfaz MUST NOT mostrar el acceso ni disparar `GET .../puntuaciones-del-comite`
- **AND** si `revisionCerrada === false` y `estado === "Enviada"`, informa que las puntuaciones de los demás evaluadores se muestran al cerrar la revisión

#### Scenario: CA-19.4 Respuesta controlada ante rechazo del servidor en puntuaciones del comité
- **GIVEN** una llamada a `GET .../puntuaciones-del-comite` que responde `403`, `404` o `422`
- **WHEN** `PanelPuntuacionesDelComite` recibe `ErrorDeApi`
- **THEN** muestra una `Alerta` con `error.mensaje` sin revelar notas ni puntajes
