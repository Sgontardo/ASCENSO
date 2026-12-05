# web-frontend Specification

## Purpose
Base compartida del frontend web de ASCENSO en React y Next.js: define los tokens visuales y componentes reutilizables del Design System oficial de Figma, la arquitectura modular por áreas de negocio, el shell de navegación del portal, el cliente HTTP con manejo uniforme de errores y el control de acceso en interfaz por sesión y roles de Keycloak.

## Requirements

### Requirement: Arquitectura modular por áreas en Next.js
La aplicación web en `src/Web/` MUST utilizar Next.js (App Router + TypeScript) organizando rutas delgadas bajo `src/app/(portal)/<area>/`, módulos aislados por dominio en `src/features/<area>/` para las 7 áreas y piezas transversales en `src/shared/`, sin secretos ni URLs privadas hardcodeadas.

#### Scenario: Estructura modular para las 7 áreas sin acoplamiento cruzado
- **GIVEN** el directorio `src/Web/src/`
- **WHEN** se inspecciona la organización de carpetas
- **THEN** existen `shared/ui/`, `shared/api/`, `shared/auth/` y carpetas `features/` independientes para las 7 áreas (`postulacion`, `evaluacion`, `programas`, `desembolsos`, `seguimiento`, `comunicaciones`, `identidad`)
- **AND** ninguna ruta de `src/app/` contiene lógica HTTP directa, delegando en `shared/` o `features/`

### Requirement: Tokens visuales y componentes base del Design System
El módulo `src/shared/ui/` MUST implementar la paleta oficial (`#007a37`, `#fbc332`, `#38b2e3`, `#16749c`, `#c93b3b`, `#0e2419`, `#f5f6f1`, `#ffffff`, `#e2e6df`), tipografía `Plus Jakarta Sans` y los componentes reutilizables `LogoMarca`, `Boton`, `Insignia`, `Campo`, `TarjetaKpi`, `Avatar`, `Tabla` y `Modal`.

#### Scenario: Variantes de Botón e Insignia fieles al Figma
- **GIVEN** los componentes `Boton` e `Insignia` en `src/shared/ui/`
- **WHEN** se renderizan en sus 5 variantes (`Primario`, `Secundario`, `Acento`, `Fantasma`, `Peligro`) y 5 tonos (`Neutro`, `Info`, `Éxito`, `Alerta`, `Peligro`)
- **THEN** aplican las clases y tokens CSS oficiales correspondientes y conservan accesibilidad HTML (`button`, contraste y foco visible)

#### Scenario: Campo y Tabla soportan estados de validación y línea de corte
- **GIVEN** un formulario con `Campo` con error y una `Tabla` con fila destacada o separador de línea de corte
- **WHEN** se renderizan en pantalla
- **THEN** `Campo` enlaza etiqueta, ayuda y mensaje de error accesible (`aria-invalid` / `aria-describedby`)
- **AND** `Tabla` muestra encabezados, estado vacío cuando no hay filas y resaltado visual configurable por fila

### Requirement: Shell del portal con navegación por rol
El layout autenticado (`ShellDelPortal`) MUST mostrar el sidebar oscuro (`#0e2419`) con `LogoMarca`, insignia del rol activo, opciones filtradas según los roles del usuario y el footer de perfil/salida, junto a una topbar con período académico, notificaciones y avatar.

#### Scenario: Filtrado de menú según rol del usuario y Jefatura del comité
- **GIVEN** un usuario autenticado con rol `MiembroDelComite` sin Jefatura vs. con Jefatura activa del comité
- **WHEN** se renderiza `ShellDelPortal`
- **THEN** el miembro estándar ve únicamente su acceso a *Mis evaluaciones*
- **AND** al tener Jefatura activa se habilita la opción de *Ranking y casos límite* con su distintivo

#### Scenario: Colapso o apertura responsiva del menú en pantallas pequeñas
- **GIVEN** un viewport móvil (< 768px) dentro del portal autenticado
- **WHEN** el usuario presiona el botón de menú en la topbar
- **THEN** puede abrir y cerrar la barra de navegación lateral sin bloquear el contenido principal

### Requirement: Cliente HTTP tipado y manejo estándar de errores
`src/shared/api/` MUST leer la base URL desde `NEXT_PUBLIC_API_URL`, enviar `Authorization: Bearer <token>` cuando exista sesión, incluir `X-Correlation-Id` y convertir errores `ProblemDetails` (`400`, `401`, `403`, `404`, `409`, `422`, `503`) en un `ErrorDeApi` tipado sin exponer trazas técnicas.

#### Scenario: Envío con token Bearer y mapeo de ProblemDetails 422 / 400
- **GIVEN** una sesión autenticada con token JWT válido
- **WHEN** `clienteHttp` recibe una respuesta `422` o `400` en formato `ProblemDetails` con detalle de validación
- **THEN** incluye la cabecera `Authorization: Bearer <token>` y `X-Correlation-Id` en la petición
- **AND** devuelve un error tipado con código HTTP, mensaje de negocio y errores por campo

#### Scenario: Respuesta 401 dispara cierre/refresco de sesión controlado
- **GIVEN** una petición desde `clienteHttp` que recibe `401 Unauthorized`
- **WHEN** se procesa la respuesta
- **THEN** invoca el callback de sesión expirada registrado por `shared/auth/` y rechaza con `ErrorDeApi`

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
