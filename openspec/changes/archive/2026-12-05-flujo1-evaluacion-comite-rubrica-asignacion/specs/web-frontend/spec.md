# Delta Spec — `web-frontend` (Flujo 1 del Área 2: Comité Evaluador, Rúbrica y Asignación)

## MODIFIED Requirements

### Requirement: Sesión Keycloak y guardia de rutas
`src/shared/auth/` MUST proteger las rutas bajo `(portal)` redirigiendo a `/login` si no hay sesión, restringir rutas según roles permitidos mostrando acceso denegado sin revelar datos, soportar la verificación opcional de segundo factor (`requiereSegundoFactor`) mostrando acceso denegado con aviso de verificación en dos pasos (`amr: otp`) cuando `conSegundoFactor` sea falso, y habilitar el selector de sesión simulada únicamente cuando `NEXT_PUBLIC_AUTH_MODO=simulado` en desarrollo o pruebas. La autorización definitiva y el alcance por programa MUST validarse en el servidor mediante el JWT.

#### Scenario: Usuario no autenticado o sin rol requerido en ruta protegida
- **GIVEN** un usuario sin sesión o con rol `Postulante` intentando abrir una ruta restringida a `Coordinador`
- **WHEN** la ruta es evaluada por `GuardiaDeRuta`
- **THEN** sin sesión redirige a `/login`
- **AND** autenticado sin permiso muestra la vista de acceso denegado (`403`) sin consultar los datos del recurso

#### Scenario: Coordinador sin verificación en dos pasos en ruta del Área 2
- **GIVEN** un usuario autenticado con rol `Coordinador` y `conSegundoFactor: false`
- **WHEN** intenta abrir una ruta protegida con `requiereSegundoFactor` (`/evaluacion/comite`, `/evaluacion/rubrica` o `/evaluacion/asignaciones`)
- **THEN** `GuardiaDeRuta` muestra acceso denegado (`403`) indicando que se requiere verificación en dos pasos (`2FA`)
- **AND** no renderiza la vista ni dispara peticiones al microservicio de Evaluación

#### Scenario: Modo simulado restringido a desarrollo y pruebas
- **GIVEN** `NODE_ENV === "production"` con intento de activar sesión simulada
- **WHEN** se inicializa el proveedor de sesión
- **THEN** el modo simulado permanece deshabilitado y exige configuración Keycloak real (`NEXT_PUBLIC_KEYCLOAK_*`)

## ADDED Requirements

### Requirement: Contexto de programa, ciclo y navegación del Flujo 1 de Evaluación
Las rutas `/evaluacion`, `/evaluacion/comite`, `/evaluacion/rubrica` y `/evaluacion/asignaciones` MUST proteger las operaciones del Flujo 1 para `Coordinador` con 2FA (`requiereSegundoFactor`), ofrecer navegación secuencial con `PasoAPaso` preservando `programaId` y `cicloId`, y aislar la vista de `MiembroDelComite`. (RF-06, RF-07, RF-37)

#### Scenario: Coordinador con 2FA navega el panel del Flujo 1 con programa y ciclo activos
- **GIVEN** un usuario `Coordinador` con `conSegundoFactor: true` y al menos un programa a cargo en sesión
- **WHEN** abre `/evaluacion` con o sin parámetros `?programaId=&cicloId=`
- **THEN** visualiza el indicador `PasoAPaso` con los pasos *Comité evaluador*, *Rúbrica* y *Asignación*, el selector/contexto de programa y ciclo, el resumen del estado actual del Flujo 1 y accesos directos a `/evaluacion/comite`, `/evaluacion/rubrica` y `/evaluacion/asignaciones` conservando `?programaId=&cicloId=`
- **AND** si existen evaluaciones anuladas pendientes de reasignación, ve una alerta destacada con enlace directo a `/evaluacion/asignaciones`

#### Scenario: MiembroDelComite sin rol Coordinador accede a /evaluacion
- **GIVEN** un usuario con rol `MiembroDelComite` (sin rol `Coordinador`)
- **WHEN** abre `/evaluacion`
- **THEN** visualiza la entrada correspondiente a sus evaluaciones pendientes (Flujo 2) sin controles de configuración de comité, rúbrica ni asignación
- **AND** el frontend no dispara peticiones a los endpoints de `CoordinadorDelPrograma`

#### Scenario: Rol sin permiso intenta abrir subrutas del Flujo 1
- **GIVEN** un usuario autenticado con rol `AdministradorFinanciero`, `Postulante` o `MiembroDelComite` sin rol `Coordinador`
- **WHEN** intenta abrir `/evaluacion/comite`, `/evaluacion/rubrica` o `/evaluacion/asignaciones`
- **THEN** `GuardiaDeRuta` muestra acceso denegado (`403`) sin consultar los endpoints del backend

### Requirement: Pantalla de conformación del comité evaluador (HU-14)
La ruta `/evaluacion/comite` MUST permitir al Coordinador responsable consultar el comité del programa, buscar candidatos con rol `MiembroDelComite`, agregar o reactivar miembros, designar o reemplazar la Jefatura única, desactivar miembros con confirmación, advertir si hay menos de dos activos y alertar reasignaciones pendientes. (RF-06, HU-14, RN-07, RD-37 a RD-39, RD-54)

#### Scenario: CA-14.1 Consulta del comité e incorporación múltiple de miembros
- **GIVEN** un Coordinador responsable en `/evaluacion/comite` para su programa activo
- **WHEN** busca candidatos con rol `MiembroDelComite`, selecciona un miembro interno y uno externo y confirma agregar
- **THEN** el frontend envía `POST /api/evaluacion/programas/{programaId}/comite/miembros` con los `usuarioIds` seleccionados
- **AND** actualiza la tabla mostrando nombre, tipo (`Interno` o `Externo`), estado (`Activo` o `Inactivo`) y condición de Jefatura

#### Scenario: FA-2 Búsqueda de candidatos sin resultados con rol de evaluador
- **GIVEN** un término de búsqueda en el buscador de candidatos que no coincide con ningún usuario con rol `MiembroDelComite`
- **WHEN** `GET /api/evaluacion/programas/{programaId}/comite/candidatos?texto=...` devuelve una lista vacía con mensaje informativo
- **THEN** la pantalla muestra ese mensaje indicando que la persona debe darse de alta primero como Miembro del comité evaluador en el Área 7
- **AND** no permite agregar usuarios sin ese rol

#### Scenario: CA-14.2 Advertencia no bloqueante con menos de dos miembros activos (RN-07, FA-1)
- **GIVEN** una operación de incorporación o desactivación que deja al comité con menos de dos miembros activos
- **WHEN** el servidor responde `200` incluyendo la advertencia en `advertencias`
- **THEN** los cambios se reflejan normalmente en pantalla
- **AND** se muestra la alerta visible `"El comité necesita al menos dos miembros activos para cumplir el mínimo de evaluaciones"` sin bloquear la operación

#### Scenario: CA-14.3 Designación y reemplazo de Jefatura del comité (FA-4)
- **GIVEN** un comité con al menos dos miembros activos y uno de ellos designado como Jefatura actual
- **WHEN** el Coordinador designa como Jefatura a otro miembro activo
- **THEN** envía `PUT /api/evaluacion/programas/{programaId}/comite/jefatura` con `{ usuarioId }`
- **AND** solo el nuevo miembro queda marcado con el distintivo de Jefatura en la tabla
- **AND** los miembros inactivos no ofrecen la acción de designar Jefatura

#### Scenario: CA-14.4 Desactivación de miembro con confirmación y alerta de reasignación (FA-3, RD-38, RD-39)
- **GIVEN** un miembro activo del comité
- **WHEN** el Coordinador pulsa desactivar y confirma en el diálogo `Modal` (que advierte la anulación de evaluaciones `Asignadas` o `En borrador`, la conservación de `Enviadas` y la pérdida de Jefatura si aplica)
- **THEN** envía `POST /api/evaluacion/programas/{programaId}/comite/miembros/{usuarioId}/desactivacion`
- **AND** actualiza el listado mostrando al miembro como `Inactivo` (y sin Jefatura si la tenía)
- **AND** consulta `GET /api/evaluacion/programas/{programaId}/evaluaciones/requieren-reasignacion` para mostrar la alerta de postulaciones que necesitan reasignación con acceso a `/evaluacion/asignaciones`

#### Scenario: RD-37 Reincorporación de miembro inactivo y manejo de errores del servidor
- **GIVEN** un miembro que figura `Inactivo` en el comité o una respuesta `403`, `409` o `422` del backend
- **WHEN** el Coordinador vuelve a agregar al miembro inactivo o el servidor rechaza una acción
- **THEN** en reincorporación el servidor lo devuelve `Activo` sin duplicado y la tabla actualiza su estado
- **AND** ante `ErrorDeApi` (`403`, `409`, `422`) se muestra una `Alerta` con `error.mensaje` sin corromper la vista actual

### Requirement: Pantalla de definición y consulta de la rúbrica de evaluación (HU-15)
La ruta `/evaluacion/rubrica` MUST permitir consultar la rúbrica del ciclo (`Borrador`, `Vigente` o `Congelada`), copiar opcionalmente la del ciclo anterior sin guardar automáticamente, editar criterios y parámetros validando suma exacta al 100%, conservar la versión `Vigente` ante fallos y bloquear edición si está `Congelada`. (RF-07, HU-15, RN-06a, RN-06b, RD-06, RD-08, RD-40, RD-42, RD-43, RD-45, RD-46)

#### Scenario: CA-15.1 Consulta de rúbrica nueva y guardado válido como Vigente
- **GIVEN** un ciclo cuya rúbrica inicia en `Borrador` sin criterios
- **WHEN** el Coordinador agrega criterios válidos cuyos pesos suman `100` (incluyendo decimales exactos como `33.33`, `33.33`, `33.34`), rangos `minimo < maximo`, umbral `0..100` y puntaje mínimo opcional `0..100`, y guarda
- **THEN** envía `PUT /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/rubrica`
- **AND** la pantalla actualiza la insignia de estado a `Vigente` con la definición guardada

#### Scenario: RD-45 Copia no destructiva de la rúbrica del ciclo anterior
- **GIVEN** una rúbrica en `Borrador` con `hayRubricaAnterior === true`
- **WHEN** el Coordinador pulsa "Copiar del ciclo anterior"
- **THEN** consulta `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/rubrica/ciclo-anterior`
- **AND** si devuelve `200`, precarga criterios, umbral y puntaje mínimo en el formulario local manteniendo el estado en `Borrador` sin ejecutar `PUT` hasta que el usuario guarde explícitamente
- **AND** si devuelve `204`, informa al usuario que no existe una rúbrica anterior para copiar

#### Scenario: CA-15.2 y CA-15.3 Validación local de suma de pesos, rangos, decimales y nombres repetidos
- **GIVEN** una rúbrica editable (`Borrador` o `Vigente`) en el editor
- **WHEN** la suma de pesos es distinta de `100` (p. ej. `95` o `0`), algún criterio tiene nombre vacío o repetido (ignorando mayúsculas y espacios en los extremos), peso `<= 0`, rango `10–5`, `5–5` o `-1–10`, más de dos decimales, umbral fuera de `0..100` o puntaje mínimo fuera de `0..100`
- **THEN** el editor muestra el total actual exacto y los mensajes de error por campo/regla (incluyendo `"La suma de los pesos debe ser exactamente 100%. Suma actual: {X}%"`)
- **AND** impide el envío del `PUT` mientras existan errores locales

#### Scenario: RD-40 Modificación de rúbrica Vigente rechazada por el servidor conserva la versión previa
- **GIVEN** una rúbrica `Vigente` modificada en pantalla y enviada mediante `PUT`
- **WHEN** el backend responde `422` o `400` con `ProblemDetails`
- **THEN** la pantalla muestra el detalle del error en `Alerta`
- **AND** la rúbrica conserva su estado `Vigente` sin retroceder a `Borrador` ni perder el acceso a restablecer la versión vigente

#### Scenario: CA-15.5 Rúbrica Congelada en modo solo lectura (RN-06b, FA-4)
- **GIVEN** una rúbrica con estado `Congelada` devuelta por `GET`
- **WHEN** se renderiza `/evaluacion/rubrica`
- **THEN** muestra el aviso `"La rúbrica está congelada porque la evaluación del ciclo ya comenzó."`
- **AND** los botones de agregar/quitar criterios, copiar del ciclo anterior y guardar permanecen deshabilitados u ocultos, con los campos en solo lectura

#### Scenario: RD-46 Ciclo inexistente o perteneciente a otro programa
- **GIVEN** un `cicloId` inexistente o de otro programa para el que el backend responde `404`
- **WHEN** se consulta o guarda la rúbrica
- **THEN** se muestra el mensaje controlado de ciclo no encontrado sin revelar información de otros programas

### Requirement: Pantalla de bandeja de asignación de postulaciones (HU-16)
La ruta `/evaluacion/asignaciones` MUST mostrar la bandeja de asignación del ciclo, bloquearla si la rúbrica está en `Borrador` o la revisión cerró, exigir fecha límite futura en la primera asignación, resaltar `"Requiere reasignación"`, cargar evaluadores disponibles sin conflictos y confirmar el lote atómicamente. (RF-06, HU-16, RN-02, RN-03, RN-07, RD-06, RD-07, RD-41, RD-47 a RD-55)

#### Scenario: RD-41 y RD-55 Bloqueos por rúbrica en Borrador o revisión cerrada
- **GIVEN** una bandeja donde `estadoRubrica === "Borrador"` o `revisionCerrada === true`
- **WHEN** se renderiza `/evaluacion/asignaciones`
- **THEN** con rúbrica en `Borrador` muestra aviso indicando que debe definir una rúbrica `Vigente` (con enlace a `/evaluacion/rubrica`) y deshabilita la confirmación de asignaciones
- **AND** con `revisionCerrada === true` informa que el periodo de revisión del ciclo está cerrado y deshabilita la asignación mediante HU-16

#### Scenario: CA-16.5 Primera asignación exige fecha límite futura y advierte congelamiento de rúbrica
- **GIVEN** una bandeja con `estadoRubrica === "Vigente"` y `esPrimeraAsignacion === true`
- **WHEN** el Coordinador intenta confirmar la asignación sin fecha límite o con una fecha anterior o igual al momento actual
- **THEN** la UI bloquea el envío e informa que debe indicar una fecha límite de revisión posterior al momento actual
- **AND** muestra un aviso explícito indicando que al confirmar la primera asignación la rúbrica pasará a estado `Congelada`
- **AND** cuando `esPrimeraAsignacion === false`, muestra la fecha límite existente en solo lectura y envía `fechaLimiteDeRevision: null`

#### Scenario: CA-16.4 y FA-4 Selector de evaluadores disponibles sin conflictos ni duplicados
- **GIVEN** una postulación en la bandeja
- **WHEN** el Coordinador abre el selector de evaluadores para esa postulación
- **THEN** consulta `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/asignaciones/postulaciones/{postulacionId}/evaluadores-disponibles`
- **AND** muestra únicamente los evaluadores devueltos (activos, sin conflicto en el ciclo y sin evaluación previa de esa postulación) evitando selecciones duplicadas (FA-6)
- **AND** si el listado viene vacío (FA-4), muestra el mensaje del servidor junto a un enlace hacia `/evaluacion/comite`

#### Scenario: CA-16.2, CA-16.3, FA-1 y FA-2 Mínimo de dos evaluaciones y excepción de evaluador único
- **GIVEN** una postulación preparada en el lote cuya cantidad total de evaluaciones válidas (`validas + seleccionados`) es `1` y `tieneExcepcion === false`
- **WHEN** el Coordinador no ingresa justificación o escribe solo espacios (`"   "`) e intenta confirmar
- **THEN** no se envía el `POST` y se muestra `"Debe justificar la excepción de evaluador único"`
- **AND** cuando ingresa una justificación no vacía (p. ej. `"Comité reducido por licencia de un miembro"`), habilita el envío con esa justificación
- **AND** cuando `validas + seleccionados >= 2` o `tieneExcepcion === true`, no exige justificación

#### Scenario: CA-16.1, CA-16.6 y RD-49 Confirmación atómica del lote y manejo de errores 422 / 409
- **GIVEN** una o varias postulaciones seleccionadas en el lote con sus evaluadores válidos (incluyendo una postulación marcada como `"Requiere reasignación"`)
- **WHEN** el Coordinador confirma la asignación
- **THEN** envía una única petición `POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/asignaciones`
- **AND** ante `200`, recarga la bandeja reflejando las nuevas evaluaciones válidas, la rúbrica `Congelada` (si era primera asignación) y la desaparición de `"Requiere reasignación"` al completarse el mínimo (RD-54)
- **AND** ante `422` o `409`, muestra el mensaje de `ErrorDeApi` conservando las selecciones del lote (y ofreciendo recargar la bandeja ante conflicto de concurrencia `409`)

### Requirement: Habilitación de CORS en el microservicio de Evaluación para el frontend local
`Ascenso.Evaluacion.Api` MUST configurar una política CORS parametrizada por configuración (`Cors:OrigenesPermitidos` / `CORS_ORIGENES_PERMITIDOS`) que permita en desarrollo peticiones desde el origen del frontend (`http://localhost:3000`) con cabeceras `Authorization`, `Content-Type` y `X-Correlation-Id` y exponga `X-Correlation-Id`, rechazando orígenes no autorizados.

#### Scenario: Preflight OPTIONS y petición GET desde origen permitido vs no permitido
- **GIVEN** `Ascenso.Evaluacion.Api` configurado con origen permitido `http://localhost:3000`
- **WHEN** recibe una petición `OPTIONS` o `GET` con cabecera `Origin: http://localhost:3000`
- **THEN** responde con `Access-Control-Allow-Origin: http://localhost:3000` permitiendo `Authorization`, `Content-Type` y `X-Correlation-Id`
- **AND** cuando recibe una petición desde un origen no listado (p. ej. `http://origen-no-autorizado.local`), no emite cabecera `Access-Control-Allow-Origin`
