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

### Requirement: Despliegue del portal en contenedor Next.js

El portal `src/Web` MUST construirse y ejecutarse como un contenedor Next.js con `next start` en el
puerto `3000`, y `docker-compose.yml` MUST exponer un servicio `web` que lo publique en el host.

#### Scenario: Construcción y arranque del portal

- **WHEN** se ejecuta `docker compose up -d --build web`
- **THEN** la imagen se construye con `npm ci` y `npm run build`
- **AND** el contenedor sirve el portal en `http://localhost:3000`

#### Scenario: Portal sin cambios de Next.js

- **WHEN** se revisa la configuración del portal
- **THEN** el despliegue usa `next start` y no exige cambiar `next.config.ts` a `output: "standalone"`

### Requirement: Configuración de build del portal

El portal MUST recibir en tiempo de build las variables públicas (`NEXT_PUBLIC_*`) y los destinos de
las rewrites de Postulaciones y Programas, de modo que el navegador use las URLs públicas y el
servidor del portal use los nombres internos de Compose.

#### Scenario: Navegador y Keycloak con URLs públicas

- **WHEN** el portal se construye con `NEXT_PUBLIC_API_URL=http://localhost:5002` y
  `NEXT_PUBLIC_KEYCLOAK_URL=http://localhost:8080`
- **THEN** el navegador llama a Evaluación y a Keycloak por esas URLs
- **AND** el login redirige al realm `ascenso`

#### Scenario: Rewrites hacia los servicios internos

- **WHEN** el portal se construye con `POSTULACIONES_API_URL=http://postulacion:8080` y
  `PROGRAMAS_API_URL=http://programas:8080`
- **THEN** las rutas `/api/postulaciones/*` y `/api/programas/*` se resuelven contra los servicios
  internos de Compose

### Requirement: Coherencia de puerto, redirect y CORS

El portal MUST ejecutarse en el origen configurado en el cliente público de Keycloak y en los orígenes
permitidos por Evaluación, de forma que el flujo Authorization Code + PKCE y las llamadas al API no se
bloqueen por redirect o CORS.

#### Scenario: Login y llamadas desde el portal

- **GIVEN** el portal publicado en `http://localhost:3000` y el cliente `ascenso-web` con redirect
  `http://localhost:3000/*`
- **WHEN** el usuario inicia sesión y el portal llama a Evaluación
- **THEN** Keycloak regresa al portal y Evaluación acepta el origen `http://localhost:3000`

#### Scenario: Cambio de puerto del portal

- **WHEN** se cambia `WEB_PORT` a un valor distinto de `3000`
- **THEN** el redirect del cliente `ascenso-web` y los orígenes permitidos de Evaluación se ajustan al
  nuevo origen antes de la demo

### Requirement: Panel de indicadores en tiempo real en el portal
El portal MUST ofrecer a la Dirección, en `/reporteria/indicadores`, los postulantes activos, la tasa de aprobación, el presupuesto ejecutado frente al disponible y los becarios en riesgo del periodo elegido, con el detalle de cada indicador, y MUST recalcularlos cuando Reportería avise por `/hubs/indicadores` que los datos cambiaron. (HU-80)

#### Scenario: Indicadores del periodo actual
- **GIVEN** la Dirección abre el panel
- **WHEN** carga sin filtros
- **THEN** ve los cuatro indicadores del periodo actual y la hora de los datos

#### Scenario: Actualización en vivo
- **GIVEN** el panel abierto
- **WHEN** llega `indicadoresActualizados`
- **THEN** el portal vuelve a pedir el panel con los mismos filtros y marca que se actualizó en vivo

#### Scenario: Sin permiso
- **GIVEN** un usuario sin el permiso `VerPanelDeIndicadores`
- **WHEN** abre el panel
- **THEN** ve que no tiene permiso y no se muestran indicadores

### Requirement: Privacidad de mi beca en el portal
El portal MUST ofrecer al Becario, en `/reporteria/privacidad`, por cada una de sus becas: los donantes de su programa, los datos que se compartirían, los que nunca se comparten, el estado actual del consentimiento y su historial; y MUST permitirle otorgarlo eligiendo solo entre los datos que la API declara compartibles (con el texto del testimonio cuando lo elige) y retirarlo en cualquier momento. Los datos que nunca se comparten MUST mostrarse solo como información, sin opción para autorizarlos. (RF-33, HU-67, CA-67.1 a CA-67.4)

#### Scenario: Becario que nunca decidió
- **GIVEN** un becario sin consentimiento registrado
- **WHEN** abre Mi privacidad
- **THEN** ve el estado «Sin decisión», los donantes de su programa y los datos que se compartirían y los que nunca se comparten

#### Scenario: Otorgar con testimonio
- **GIVEN** un becario en Mi privacidad
- **WHEN** marca Nombre, Carrera y Testimonio, escribe el testimonio y confirma
- **THEN** el portal envía esos tres datos con el texto y muestra el estado «Otorgado» con su fecha

#### Scenario: Testimonio sin texto
- **GIVEN** un becario que marcó Testimonio
- **WHEN** confirma sin escribir el texto
- **THEN** el portal no envía la solicitud e indica que falta el testimonio

#### Scenario: Retirar
- **GIVEN** un becario con consentimiento Otorgado
- **WHEN** elige Retirar consentimiento
- **THEN** el estado pasa a «Retirado» y el cambio aparece en el historial

### Requirement: Reportes de impacto en el portal
El portal MUST permitir a la Dirección, en `/reporteria/impacto`, elegir donante, programas opcionales y periodo; generar el reporte y ver su vista previa con la fecha y hora de corte, la sección agregada por programa y los perfiles individuales autorizados; descargar el PDF; exportarlo y enviarlo al contacto del donante; ver los reportes anteriores del donante; y programar o cancelar el envío automático al cierre de cada periodo. (RF-34, HU-68)

#### Scenario: Vista previa
- **GIVEN** la Dirección eligió donante y periodo
- **WHEN** genera el reporte
- **THEN** ve la vista previa con la fecha y hora de corte y los becarios por programa

#### Scenario: Periodo sin datos
- **GIVEN** un donante sin aportes ni becarios en el periodo elegido
- **WHEN** la Dirección genera el reporte
- **THEN** el portal muestra que no hay datos y conserva el donante y el periodo elegidos

#### Scenario: Donante sin correo
- **GIVEN** un reporte generado para un donante sin correo válido
- **WHEN** la Dirección elige Exportar y enviar
- **THEN** el portal muestra el aviso de actualizar el contacto y deja disponible la descarga del PDF

#### Scenario: Envío programado
- **GIVEN** un donante sin envío programado
- **WHEN** la Dirección programa el envío al cierre de cada periodo
- **THEN** la programación aparece activa y se puede cancelar

### Requirement: Consolidado institucional en el portal
El portal MUST ofrecer a la Dirección, en `/reporteria/consolidado`, los totales institucionales filtrados por periodo y programa y agrupados según elija, con el aviso del servidor cuando no hay datos, y MUST permitir exportarlos en CSV o PDF. (RF-35, HU-69)

#### Scenario: Consulta agrupada
- **GIVEN** la Dirección en el consolidado
- **WHEN** elige el periodo 2026-2 y agrupa por programa
- **THEN** ve los totales y una fila por programa

#### Scenario: Sin datos
- **GIVEN** filtros sin datos
- **WHEN** la Dirección consulta
- **THEN** ve el aviso de que no hay datos y los filtros se conservan

#### Scenario: Exportación en segundo plano
- **GIVEN** la Dirección con todos los periodos y programas
- **WHEN** exporta en PDF
- **THEN** el portal indica que el archivo se prepara y avisará al terminar

### Requirement: Consulta de la bitácora en el portal
El portal MUST ofrecer a la Dirección y a la Coordinación, en `/reporteria/bitacora`, la búsqueda por entidad, persona, actor, acción, programa y rango de fechas con resultados paginados, el detalle de cada registro y su exportación en CSV o PDF; MUST NOT ofrecer ninguna acción para editar o borrar registros. (RF-36, HU-71)

#### Scenario: Búsqueda por acción
- **GIVEN** la Dirección en la bitácora
- **WHEN** busca la acción PostulacionEnviada entre dos fechas
- **THEN** ve los registros que coinciden con quién, cuándo y la entidad

#### Scenario: Detalle de un registro
- **GIVEN** un resultado de la búsqueda
- **WHEN** la Dirección lo abre
- **THEN** ve el estado anterior, el nuevo, la justificación y los datos del registro, sin opciones para modificarlo

### Requirement: Exportación para auditoría en el portal
El portal MUST ofrecer a la Administración financiera y a la Dirección, en `/reporteria/auditoria`, la vista previa del paquete por programa y periodo o rango, su confirmación, la lista de sus exportaciones con estado y faltantes, la descarga del paquete mientras el enlace esté vigente y la regeneración cuando venció. (RF-37, HU-72)

#### Scenario: Vista previa y confirmación
- **GIVEN** el Administrador financiero eligió programa y periodo
- **WHEN** pide la vista previa y confirma
- **THEN** ve cuántos desembolsos, aportes y documentos incluirá y la exportación aparece en su lista

#### Scenario: Enlace vencido
- **GIVEN** una exportación cuyo enlace venció
- **WHEN** el usuario la ve en su lista
- **THEN** el portal ofrece regenerarla en lugar de descargarla

### Requirement: Centro de notificaciones con campana en tiempo real (HU-62)
The portal MUST show in the topbar bell the number of unread notifications of the signed-in user, update it live from the `notificacionNueva` event of `/hubs/notificaciones`, and offer `/comunicaciones/notificaciones` to list notifications page by page, mark one as read and follow its link.

#### Scenario: Llega una notificación mientras el usuario navega
- **GIVEN** un usuario con 2 notificaciones no leídas y la campana mostrando 2
- **WHEN** el hub envía `notificacionNueva`
- **THEN** la campana muestra 3 sin recargar la página

#### Scenario: Marcar como leída
- **GIVEN** el centro de notificaciones con una notificación no leída
- **WHEN** el usuario la marca como leída
- **THEN** el portal llama a `POST /api/comunicaciones/notificaciones/{id}/leida` y la muestra como leída

#### Scenario: Sin notificaciones
- **WHEN** el usuario abre el centro y no tiene notificaciones
- **THEN** ve un estado vacío que lo explica

### Requirement: Consultas del postulante o becario (HU-65)
The portal MUST let a `Postulante` or `Becario` list their consultations, open a new one about an own application or scholarship with subject, message and an optional PDF/JPG/PNG attachment, read the thread, write and close it, refreshing live from `consultaActualizada`.

#### Scenario: Abrir una consulta válida
- **GIVEN** un postulante con una postulación propia
- **WHEN** elige la postulación, escribe un asunto de al menos 3 caracteres y un mensaje y envía
- **THEN** el portal envía `POST /api/comunicaciones/consultas` en multipart con un `idCliente` y muestra la consulta en «Abierta»

#### Scenario: Asunto demasiado corto
- **WHEN** el postulante envía un asunto de 2 caracteres
- **THEN** el portal muestra el aviso en el campo y no envía la consulta

#### Scenario: Consulta cerrada
- **GIVEN** una consulta en estado `Cerrada`
- **WHEN** el solicitante abre el hilo
- **THEN** no ve el formulario para escribir y se le sugiere abrir una consulta nueva

### Requirement: Bandeja de consultas del personal (HU-66)
The portal MUST let a `Coordinador`, `Direccion` or `AdministradorFinanciero` see the consultations in their scope filtered by state, highlighted when they exceed the business-day limit, and from the thread answer, derive to the financial administrator and close them.

#### Scenario: Filtrar por estado
- **WHEN** el coordinador elige el estado «Abierta»
- **THEN** el portal pide `GET /api/comunicaciones/consultas/bandeja?estado=Abierta`

#### Scenario: Consulta sin respuesta resaltada
- **GIVEN** una consulta con `resaltada = true`
- **WHEN** se muestra la bandeja
- **THEN** la fila indica los días hábiles sin respuesta

#### Scenario: Derivar al Administrador financiero
- **WHEN** el coordinador deriva una consulta
- **THEN** el portal envía `POST /api/comunicaciones/consultas/{id}/derivacion` con `rol = AdministradorFinanciero`

### Requirement: Calendario académico en el portal
El portal MUST ofrecer a la Dirección, con segundo factor, en `/identidad/calendario`, la lista de periodos con su estado, la creación de un periodo, la edición de fechas según su estado, la eliminación de un periodo Futuro y el adelanto de un periodo Futuro a Actual con justificación y confirmación. (RF-38, HU-78)

#### Scenario: Crear un periodo
- **GIVEN** la Dirección en el calendario
- **WHEN** crea 2027-1 con inicio anterior al fin
- **THEN** el periodo aparece en la lista como Futuro

#### Scenario: Código con formato inválido
- **GIVEN** la Dirección creando un periodo
- **WHEN** escribe el código 2027-A
- **THEN** el portal no envía la solicitud e indica el formato AAAA-N

#### Scenario: Acciones según el estado
- **GIVEN** un periodo Anterior, uno Actual y uno Futuro
- **WHEN** la Dirección ve la lista
- **THEN** el Anterior no tiene acciones, el Actual solo permite editar su fin y el Futuro permite editar, eliminar y adelantar

#### Scenario: Adelantar sin justificación
- **GIVEN** un periodo Futuro
- **WHEN** la Dirección intenta adelantarlo sin justificación o sin confirmar
- **THEN** el portal no envía la solicitud

#### Scenario: Sin periodo siguiente
- **GIVEN** un periodo Actual que termina en 30 días o menos y ningún periodo Futuro
- **WHEN** la Dirección abre el calendario
- **THEN** ve un aviso para crear el periodo siguiente

### Requirement: Declaración de conflictos de interés en el portal
El portal MUST permitir al Coordinador y a la Dirección, con segundo factor, en `/identidad/conflictos`, buscar a un postulante viendo solo su nombre, cédula y programa, y declarar un conflicto con causa, explicación no vacía y confirmación de que no se puede deshacer; y MUST listar las declaraciones propias. (RF-39, HU-79, CA-79.4)

#### Scenario: Búsqueda sin abrir el expediente
- **GIVEN** un Coordinador que busca a un postulante
- **WHEN** el portal muestra los resultados
- **THEN** cada resultado muestra solo nombre, cédula y programa

#### Scenario: Sin explicación o sin confirmar
- **GIVEN** un Coordinador declarando un conflicto
- **WHEN** no escribe la explicación o no marca la confirmación
- **THEN** el portal no envía la declaración

#### Scenario: Declaración registrada
- **GIVEN** un Coordinador que eligió al postulante, la causa Parentesco y escribió la explicación
- **WHEN** confirma
- **THEN** la declaración aparece en Mis declaraciones

### Requirement: Reasignación del responsable en el portal
El portal MUST ofrecer a la Dirección, con segundo factor, en `/identidad/reasignaciones`, las reasignaciones pendientes y asignadas sin la explicación del conflicto, y la asignación del responsable alterno entre usuarios activos de Coordinación o Dirección distintos del declarante. (RF-39, HU-79 paso 6, FA-2)

#### Scenario: Asignar alterno
- **GIVEN** una reasignación pendiente de un conflicto declarado por un Coordinador
- **WHEN** la Dirección elige a otro Coordinador activo y asigna
- **THEN** la reasignación queda Asignada

#### Scenario: Declaró la Dirección
- **GIVEN** una reasignación pendiente de un conflicto declarado por un usuario de Dirección
- **WHEN** la Dirección abre la lista de alternos
- **THEN** solo se ofrecen otros usuarios de Dirección

### Requirement: Arquitectura del módulo web de Desembolsos y componente reutilizable de OTP

El módulo `src/Web/src/features/desembolsos` MUST implementar el patrón puerto/adaptador (`fuenteHttp` vía `/api/desembolsos` con `cache: "no-store"` y `fuenteSimulada`) y exponer `ConfirmacionOtp` reutilizable, usando los tokens de `globals.css` y componentes de `src/shared/ui/`. El OTP MUST NOT persistirse en almacenamiento del navegador.

#### Scenario: Alternancia de fuente y trazabilidad HTTP

- **WHEN** se opera con sesión Keycloak activa y se consulta un recurso de Desembolsos
- **THEN** `fuenteHttp` envía la petición a `/api/desembolsos/...` con `Authorization`, `X-Correlation-Id` y `cache: "no-store"`, y en modo simulado usa `fuenteSimulada`

#### Scenario: Manejo estándar de errores OTP sin persistencia

- **WHEN** el usuario solicita y confirma una operación mediante `ConfirmacionOtp` y el servidor responde `Otp.Incorrecto`, `Otp.Vencido`, `429` o `503`
- **THEN** el componente muestra el mensaje correspondiente e intentos o acción de reinicio, limpia el código al cancelar o agotar intentos y no guarda el código en `localStorage` ni `sessionStorage`

### Requirement: Registro inicial de datos de pago del becario (HU-40)

La pantalla `/desembolsos/mi-beca/datos-de-pago` MUST permitir al `Becario` sin datos previos registrar banco, tipo de cuenta (`Corriente` o `Ahorro`), número de cuenta y titular. Tras guardar, MUST mostrar solo el número enmascarado (`•••• 1234`) y ocultar el alta si ya existen datos registrados.

#### Scenario: Registro válido y enmascaramiento (CA-40.1)

- **WHEN** un `Becario` con beca `Otorgada` o `Activa` sin datos registrados envía datos válidos en `/desembolsos/mi-beca/datos-de-pago`
- **THEN** el sistema invoca `POST /api/desembolsos/mi-beca/datos-de-pago`, muestra la cuenta enmascarada (p. ej. `•••• 1234`) y limpia `numeroDeCuenta` del estado

#### Scenario: Formato inválido y confirmación de titular tercero (CA-40.2, FA-2)

- **WHEN** el backend responde `DatosDePago.FormatoDeCuentaInvalido` o `DatosDePago.TitularTerceroSinConfirmar`
- **THEN** la pantalla señala el error conservando los campos ingresados y, para tercero, muestra un checkbox obligatorio para reenviar con `confirmaTitularTercero: true`

#### Scenario: Datos ya registrados (CA-40.3, FA-3)

- **WHEN** la consulta `GET /api/desembolsos/mi-beca/datos-de-pago` devuelve datos vigentes
- **THEN** no se ofrece el formulario de alta inicial y se habilita la acción `Modificar datos de pago`

### Requirement: Modificación de datos de pago con código de un solo uso por becario (HU-41)

Cuando existen datos vigentes, la pantalla MUST exigir modificación en dos pasos mediante `ConfirmacionOtp` (`solicitud` 202 → `confirmacion` 200) y mostrar el historial enmascarado. Solo usuarios con rol `Becario` MUST acceder a `/desembolsos/mi-beca/datos-de-pago`.

#### Scenario: Cambio válido con OTP y actualización de historial (CA-41.1)

- **WHEN** el `Becario` solicita modificar su cuenta, ingresa el código OTP válido y confirma
- **THEN** la pantalla actualiza la cuenta vigente enmascarada y refleja la cuenta anterior en el historial

#### Scenario: Código incorrecto o vencido conserva datos anteriores (CA-41.2, CA-41.3)

- **WHEN** el `Becario` ingresa un código incorrecto o vencido en `ConfirmacionOtp`
- **THEN** los datos vigentes mostrados permanecen sin cambios y se muestra el aviso de intentos restantes o de reinicio de operación

#### Scenario: Acceso restringido al rol Becario (CA-40.4)

- **WHEN** un usuario con rol `Coordinador` o `MiembroDelComite` intenta abrir `/desembolsos/mi-beca/datos-de-pago`
- **THEN** `GuardiaDeRuta` muestra acceso denegado (403) sin exponer datos de pago

### Requirement: Modificación e historial de datos de pago por Administrador financiero (HU-41 FA-4)

La pantalla `/desembolsos/becarios/[becarioId]/datos-de-pago` MUST permitir al `AdministradorFinanciero` con 2FA consultar el historial enmascarado y modificar los datos de pago de un becario usando `ConfirmacionOtp` contra `/api/desembolsos/becarios/{becarioId}/datos-de-pago/*`.

#### Scenario: Cambio por finanzas con 2FA y OTP (CA-41.5)

- **WHEN** un `AdministradorFinanciero` con segundo factor activo confirma la modificación con un código OTP válido
- **THEN** se invocan los endpoints de `becarios/{becarioId}/datos-de-pago/modificacion/*`, se actualiza la vista enmascarada y se recarga el historial

#### Scenario: Denegación sin rol financiero o sin 2FA

- **WHEN** un usuario sin rol `AdministradorFinanciero` o sin segundo factor intenta abrir `/desembolsos/becarios/[becarioId]/datos-de-pago`
- **THEN** `GuardiaDeRuta` muestra acceso denegado (403) usando el mensaje específico de 2FA de Desembolsos

### Requirement: Consulta de calendario y estado de mis desembolsos del becario (HU-49)

La pantalla `/desembolsos/mi-beca` MUST mostrar al `Becario` el resumen KPI del periodo (`montoAprobado`, `totalPagado`, `pendiente`), selector de periodos disponibles y tabla de desembolsos con sus estados oficiales, alertas de suspensión y acciones pendientes.

#### Scenario: Calendario y selector de periodos (CA-49.1)

- **WHEN** el `Becario` consulta `/desembolsos/mi-beca` con desembolsos `Pagado` y `Programado` y selecciona otro periodo
- **THEN** se muestran las tarjetas KPI, la tabla con insignias de estado oficial (`Programado`, `Pagado`, `Fallido`, `Devuelto`, `Detenido`, `Cancelado`) y se recargan los datos con `?periodo=...`

#### Scenario: Pago fallido o devuelto con acción esperada (CA-49.2, FA-2)

- **WHEN** un desembolso está `Fallido` o `Devuelto` con `requiereAtencion: true`
- **THEN** la fila se resalta mostrando `motivo`, `accionEsperada` y un enlace directo a `/desembolsos/mi-beca/datos-de-pago`

#### Scenario: Beca suspendida o sin calendario (CA-49.3, FA-1, FA-3)

- **WHEN** la respuesta incluye `suspension` o `tieneCalendario: false`
- **THEN** se muestra una `Alerta` con motivo, acción esperada y fecha de revisión (si aplica), o un `EstadoVacio` con `mensajeSinCalendario` y la lista de `accionesPendientes`

### Requirement: Programación y ampliación de calendario de desembolsos (HU-42)

La sección `Becas por programar` en `/desembolsos` MUST listar las becas pendientes para el `AdministradorFinanciero` con 2FA, permitir solicitar propuesta por modalidad (`Mensual`, `PorSemestre`, `PagoDirectoALaUniversidad`), editar fechas/montos, confirmar el calendario (`201`) y agregar desembolsos a un calendario existente.

#### Scenario: Propuesta mensual o pago directo y confirmación (CA-42.1, CA-42.2)

- **WHEN** el `AdministradorFinanciero` elige una beca, selecciona modalidad y confirma la propuesta ajustada
- **THEN** la UI invoca `POST /api/desembolsos/becas/{becaId}/calendario/propuesta` y luego `POST /api/desembolsos/becas/{becaId}/calendario`, mostrando el calendario creado en estado `Programado`

#### Scenario: Tope excedido, fecha fuera de periodo o sin datos de pago (CA-42.3, FA-3, FA-5)

- **WHEN** la beca indica `tieneDatosDePago: false` o el backend devuelve `Calendario.TopeExcedido` o `Calendario.FechaFueraDelPeriodo`
- **THEN** se muestra una `Alerta` con el error exacto y el máximo disponible sin perder los desembolsos editados

#### Scenario: Ampliación de calendario existente (CA-42.6, FA-6)

- **WHEN** el `AdministradorFinanciero` agrega un desembolso a un calendario existente
- **THEN** la UI invoca `POST /api/desembolsos/becas/{becaId}/calendario/desembolsos` y actualiza la lista o informa el error de tope

### Requirement: Confirmación de desembolso pagado con código de un solo uso (HU-43)

La sección `Desembolsos programados` en `/desembolsos` MUST listar los desembolsos `Programado` filtrables por fecha, programa, beca o periodo y confirmar cada pago en dos pasos con `ConfirmacionOtp` (`solicitud` 202 → `confirmacion` 200), respetando verificación de pago parcial y estado fail-closed de Seguimiento.

#### Scenario: Confirmación exitosa en dos pasos con OTP (CA-43.1)

- **WHEN** el `AdministradorFinanciero` completa fecha de pago, monto, método, referencia y destinatario, solicita el OTP y confirma con código válido
- **THEN** la UI invoca `POST /api/desembolsos/{id}/confirmacion/solicitud` y `POST /api/desembolsos/{id}/confirmacion`, muestra el desembolso `Pagado` y actualiza la bandeja

#### Scenario: Pago parcial requiere confirmación explícita (CA-43.6, FA-3)

- **WHEN** el backend responde `Desembolso.PagoParcialSinConfirmar`
- **THEN** la UI solicita confirmar mediante checkbox que la diferencia quedará como nuevo `Programado` antes de reenviar con `confirmaPagoParcial: true` y muestra ambos registros al confirmar

#### Scenario: Beca no habilitada o Seguimiento no disponible (CA-43.3, FA-4, RD-13)

- **WHEN** el backend responde `Calendario.BecaNoHabilitada`, `Calendario.EstadoDeBecaNoVerificable` (503) o `Desembolso.YaProcesado` (409)
- **THEN** se informa claramente el motivo, no se confirma el pago y no se altera el estado mostrado como `Pagado`

### Requirement: Registro de fallas, devoluciones y bandeja de desembolsos por resolver (HU-44)

La interfaz en `/desembolsos` MUST permitir registrar falla sobre un `Programado`, registrar devolución sobre un `Pagado` y gestionar la bandeja `Por resolver` para reprogramar desembolsos `Fallido` o `Devuelto`, sin ofrecer transiciones inválidas hacia atrás (RD-14).

#### Scenario: Registro de falla y devolución con motivo obligatorio (CA-44.1, CA-44.2, FA-1, FA-2)

- **WHEN** el `AdministradorFinanciero` registra falla (fecha y motivo) o devolución (fecha, monto, moneda, motivo y referencia)
- **THEN** se invoca `POST /api/desembolsos/{id}/falla` o `/devolucion`, se exige el motivo antes de enviar y se actualiza la bandeja `Por resolver`

#### Scenario: Reprogramación y estados resultantes (CA-44.3, CA-44.4, CA-44.5)

- **WHEN** el `AdministradorFinanciero` resuelve un desembolso `Fallido` o `Devuelto` mediante `POST /api/desembolsos/{id}/reprogramacion`
- **THEN** la UI informa si se creó un nuevo desembolso `Programado`, `Detenido` (beca suspendida) o si fue `cancelado: true` (beca concluida o revocada)

### Requirement: Panel de alertas de revisión de suspensión para el Coordinador (HU-46)

La pantalla `/desembolsos/alertas-suspension` MUST mostrar únicamente al `Coordinador` con 2FA las alertas vigentes de `GET /api/desembolsos/alertas/revision-de-suspension` con becario, programa, motivo, días suspendida, número de aviso, fecha de revisión y enlace directo a la beca.

#### Scenario: Visualización de alertas vigentes y acceso directo (CA-46.1)

- **WHEN** un `Coordinador` con 2FA abre `/desembolsos/alertas-suspension` y existen revisiones vencidas
- **THEN** se listan las alertas con todos los datos requeridos y un enlace directo a `alerta.enlace`

#### Scenario: Estado vacío y guardia de acceso

- **WHEN** no existen alertas vigentes o intenta ingresar un usuario sin rol `Coordinador` o sin 2FA
- **THEN** se muestra `EstadoVacio` si está autorizado, o acceso denegado (403) si carece de rol o 2FA

### Requirement: Generación, seguimiento y exportación de reportes financieros (HU-50)

La pantalla `/desembolsos/reportes` MUST permitir a `AdministradorFinanciero`, `Direccion` y `Coordinador` con 2FA generar reportes por programa, periodo y donante, mostrar KPIs agregados sin datos personales, seguir trabajos en segundo plano (`202`) y descargar archivos CSV o PDF.

#### Scenario: Reporte síncrono con cifras agregadas (CA-50.1, CA-50.2, CA-50.4)

- **WHEN** el usuario solicita un reporte de un programa y un periodo y el backend responde `200 Completado`
- **THEN** se muestran la fecha de corte, las tarjetas KPI (`total`, `comprometido`, `desembolsado`, `disponible`) y el desglose por estado sin nombres ni identificaciones de becarios

#### Scenario: Reporte en segundo plano y descarga privada (CA-50.5, FA-2)

- **WHEN** se solicita un reporte grande y el backend responde `202` con `estado: "Generando reporte"`
- **THEN** la UI consulta `GET /api/desembolsos/reportes/financiero/{id}` periódicamente (con limpieza al desmontar) y habilita la descarga CSV/PDF vía `/archivo` al llegar a `Completado`

#### Scenario: Sin datos conservando filtros y vista ejecutiva (FA-1, FA-5)

- **WHEN** el reporte devuelve `estado: "Sin datos"` o un usuario con solo rol `Direccion` abre `/desembolsos`
- **THEN** en reportes se conserva el filtro seleccionado informando la ausencia de datos, y en `/desembolsos` `Direccion` ve acceso directo a `/desembolsos/reportes` sin invocar endpoints exclusivos de finanzas

### Requirement: Arquitectura del módulo web de Seguimiento y acceso a gestión de becas

El módulo `src/Web/src/features/seguimiento` MUST implementar el patrón puerto/adaptador (`fuenteHttp` vía `/api/seguimiento` con `cache: "no-store"` y `fuenteSimulada`) usando `globals.css` y `src/shared/ui/`. Las rutas `/seguimiento/becas` y `/seguimiento/becas/[becaId]` MUST exigir 2FA a `Coordinador`, `Direccion` y `AdministradorFinanciero`.

#### Scenario: Alternancia de fuente y trazabilidad HTTP

- **WHEN** se consulta o ejecuta una operación con sesión Keycloak activa
- **THEN** `fuenteHttp` envía la solicitud a `/api/seguimiento/...` con `Authorization`, `X-Correlation-Id` y `cache: "no-store"`, y en modo simulado usa `fuenteSimulada`

#### Scenario: Habilitación de acciones según rol y 2FA

- **WHEN** un usuario con rol `Direccion` o `AdministradorFinanciero` abre `/seguimiento/becas/[becaId]` con 2FA, o sin 2FA
- **THEN** con 2FA ve solo consulta sin botones de mutación de `Coordinador`, y sin 2FA `GuardiaDeRuta` muestra acceso denegado (403)

### Requirement: Suspensión de beca y posposición de fecha de revisión (HU-45, HU-46 FA-4)

En `/seguimiento/becas/[becaId]`, el `Coordinador` con 2FA MUST poder suspender becas `Activa` o `Renovada` indicando motivo, acción esperada y fecha de revisión o suspensión indefinida, y posponer la fecha de revisión de una beca `Suspendida` con justificación obligatoria.

#### Scenario: Suspensión válida con fecha o indefinida (HU-45)

- **WHEN** el `Coordinador` envía el formulario de suspensión con motivo, acción esperada y `fechaDeRevision` (o `revisionIndefinida: true`)
- **THEN** la UI invoca `POST /api/seguimiento/becas/{becaId}/suspender` y actualiza la insignia a `Suspendida`

#### Scenario: Posposición de fecha de revisión (HU-46 FA-4)

- **WHEN** la beca está `Suspendida` y el `Coordinador` envía nueva fecha y justificación
- **THEN** la UI invoca `POST /api/seguimiento/becas/{becaId}/suspension/posponer-revision` y exige justificación antes de enviar

### Requirement: Reactivación de beca suspendida con verificación académica (HU-47)

En `/seguimiento/becas/[becaId]`, el `Coordinador` con 2FA MUST poder reactivar una beca `Suspendida` únicamente tras confirmar el origen de verificación académica (`Proveedor` o `Constancia`), la referencia si es constancia y una justificación obligatoria.

#### Scenario: Reactivación exitosa por constancia o proveedor (CA-47.1, CA-47.2)

- **WHEN** el `Coordinador` completa justificación, elige `origenVerificacion` (`Constancia` con `referenciaConstancia` o `Proveedor`) y confirma
- **THEN** la UI invoca `POST /api/seguimiento/becas/{becaId}/reactivar` y muestra la beca en estado `Activa`

#### Scenario: Validación de referencia y estados terminales (CA-47.3)

- **WHEN** falta `referenciaConstancia` para `Constancia`, o la beca está `Revocada` o `Concluida`
- **THEN** se bloquea el envío indicando el campo faltante o se ocultan las acciones de reactivación en estados terminales

### Requirement: Revocación irreversible de beca con código de un solo uso (HU-48)

En `/seguimiento/becas/[becaId]`, el `Coordinador` con 2FA MUST poder revocar una beca `Otorgada`, `Activa`, `Renovada` o `Suspendida` con causa, motivo obligatorio y advertencia de irreversibilidad, validando OTP en dos pasos mediante `codigoOtp`.

#### Scenario: Revocación en dos pasos con OTP (CA-48.1, CA-48.2, CA-48.7)

- **WHEN** el `Coordinador` selecciona causa (`RetiroDeLaUniversidad`, `InformacionFalsa`, `IncumplimientoGrave`, `CompromisoNoEntregado` u `Otra`), escribe motivo y confirma con OTP válido
- **THEN** la UI invoca `POST /api/seguimiento/becas/{becaId}/revocar/otp` y luego `POST /api/seguimiento/becas/{becaId}/revocar` con `codigoOtp`, mostrando la beca en estado terminal `Revocada`

#### Scenario: Motivo obligatorio, conflicto concurrente y error OTP (CA-48.3, CA-48.5, CA-48.6)

- **WHEN** falta el motivo, el OTP es inválido/vencido o el backend devuelve `409` por cambio concurrente
- **THEN** no se solicita el OTP sin motivo, no se altera el estado mostrado ante error y se limpia `codigoOtp` del estado React

### Requirement: Entrega y corrección de reporte académico del becario (HU-51)

La pantalla `/seguimiento/mi-beca/reportes` MUST cargar el formulario del periodo para el `Becario`, mostrar datos certificados si existen, validar archivos PDF/JPEG/PNG de hasta 10 MiB y enviar entregas (`POST`) o correcciones (`PUT` cuando `puedeCorregir` es verdadero) como `multipart/form-data`.

#### Scenario: Entrega válida y acuse de entrega tardía

- **WHEN** el `Becario` completa el formulario, adjunta constancias válidas y envía el reporte
- **THEN** la UI envía `FormData` (`periodo`, `datos` JSON y archivos por clave exacta) a `POST /api/seguimiento/mi-beca/reportes` y muestra el acuse indicando versión, estado y si fue entrega tardía

#### Scenario: Validación de archivo inválido y corrección

- **WHEN** se intenta adjuntar un archivo distinto a PDF/JPEG/PNG o mayor a 10 MiB, o corregir un reporte con `puedeCorregir: true`
- **THEN** se rechaza en cliente antes del envío si el archivo es inválido, y la corrección usa `PUT /api/seguimiento/mi-beca/reportes/{reporteId}` manejando conflictos `409` y errores `503`

### Requirement: Consulta de evaluación de permanencia del becario (HU-54)

La pantalla `/seguimiento/mi-beca/permanencia` MUST mostrar al `Becario` el resultado de permanencia del periodo seleccionado (`resultado`, `origenReporte`, `evaluadoEn`, `condicionesIncumplidas`, `consecuencia`, `estadoPropuesta` y `siguientePaso`), o un `EstadoVacio` si aún no existe evaluación.

#### Scenario: Visualización de cumplimiento o incumplimiento

- **WHEN** el `Becario` consulta un periodo en `/seguimiento/mi-beca/permanencia`
- **THEN** se muestra la insignia del resultado, el detalle de condiciones incumplidas (si existen) y el texto orientativo `siguientePaso`, restringido al rol `Becario`

### Requirement: Bandeja y decisión de consecuencias por incumplimiento (HU-55)

La pantalla `/seguimiento/incumplimientos` MUST permitir al `Coordinador` con 2FA revisar incumplimientos pendientes, confirmar, ajustar (solo entre `permitidas`) o descartar con justificación obligatoria, exigiendo `ConfirmacionOtp` (campo `codigo`) cuando la consecuencia efectiva sea `Revocacion`.

#### Scenario: Confirmar o ajustar con OTP para revocación

- **WHEN** el `Coordinador` confirma o ajusta una consecuencia cuyo valor efectivo es `Revocacion`
- **THEN** la UI solicita OTP en `POST /api/seguimiento/becas/consecuencias/{id}/otp` y envía `codigo` en `/confirmar` o `/ajustar`, limpiando el código al finalizar o cancelar

#### Scenario: Descarte con justificación y guardia 2FA

- **WHEN** el `Coordinador` intenta descartar sin justificación o un usuario sin rol `Coordinador`/2FA accede a la ruta
- **THEN** se exige justificación antes de invocar `/descartar`, y `GuardiaDeRuta` deniega acceso (403) a usuarios no autorizados

### Requirement: Consulta y solicitud de renovación de beca del becario (HU-56)

La pantalla `/seguimiento/mi-beca/renovaciones` MUST mostrar al `Becario` la elegibilidad, ventana de renovación, periodos restantes, monto estimado e historial de solicitudes. Solo MUST habilitar `Solicitar renovación` cuando `puedeSolicitar` sea verdadero y manejar `409` por solicitud duplicada.

#### Scenario: Solicitud válida dentro de ventana

- **WHEN** el `Becario` tiene `puedeSolicitar: true` y pulsa `Solicitar renovación`
- **THEN** la UI invoca `POST /api/seguimiento/becas/{becaId}/renovaciones`, actualiza el historial y deshabilita un segundo envío

#### Scenario: No elegible o duplicada

- **WHEN** `puedeSolicitar` es falso o el backend responde `409`
- **THEN** se muestra `motivoNoElegibilidad` o el aviso de solicitud ya existente sin ocultar el historial

### Requirement: Evaluación de solicitudes de renovación y autorización tardía (HU-57, HU-58 FA-1)

La pantalla `/seguimiento/renovaciones` MUST permitir al `Coordinador` con 2FA evaluar casos con dictamen, promedio frente al mínimo y presupuesto disponible, manejando aprobación (`200`, `202` en curso, `409` presupuesto insuficiente), rechazo con motivo obligatorio y autorización de solicitud tardía.

#### Scenario: Aprobación con respuesta síncrona, en curso o sin presupuesto

- **WHEN** el `Coordinador` aprueba una renovación y el backend responde `200`, `202 ReservaEnCurso` o `409 PresupuestoInsuficiente`
- **THEN** la UI actualiza la bandeja en `200`, informa la reserva en curso en `202` o muestra monto solicitado frente al disponible en `409`

#### Scenario: Rechazo con motivo y solicitud tardía

- **WHEN** el `Coordinador` rechaza con motivo obligatorio o autoriza una solicitud tardía con plazo y justificación
- **THEN** se invoca `POST .../rechazar` o `POST /api/seguimiento/becas/{becaId}/solicitud-tardia` y se exige la presencia de motivo/justificación antes de enviar

### Requirement: Solicitud y retiro de pausa temporal del becario (HU-59)

La pantalla `/seguimiento/mi-beca/pausas` MUST mostrar al `Becario` el límite máximo de días, permitir solicitar una pausa con motivo, fechas y justificante único PDF/JPEG/PNG de hasta 10 MiB (`multipart/form-data`), y retirar solicitudes `Pendiente` (`DELETE`).

#### Scenario: Solicitud válida y retiro de pausa pendiente

- **WHEN** el `Becario` adjunta un justificante válido y envía la solicitud, o retira una pausa `Pendiente`
- **THEN** se invoca `POST /api/seguimiento/mi-beca/pausas` (`201`) o `DELETE /api/seguimiento/mi-beca/pausas/{solicitudId}` (`204`) actualizando el listado

#### Scenario: Justificante inválido o excedido

- **WHEN** falta el justificante, tiene formato distinto a PDF/JPEG/PNG o supera 10 MiB
- **THEN** la UI impide el envío en cliente (y traduce HTTP `413` si ocurre) mostrando el error claro

### Requirement: Bandeja y evaluación de solicitudes de pausa por el Coordinador (HU-60)

La pantalla `/seguimiento/pausas` MUST permitir al `Coordinador` con 2FA revisar pausas pendientes con indicador de desembolsos programados (`hayProgramados`), descargar el justificante con cabecera `Authorization`, aprobar o rechazar con motivo obligatorio.

#### Scenario: Descarga segura de justificante y decisión

- **WHEN** el `Coordinador` con 2FA descarga el justificante, aprueba o rechaza con motivo
- **THEN** la descarga usa `fetch` autenticado a `Blob` sin exponer el token en la URL, y la decisión invoca `/aprobar` o `/rechazar` actualizando la bandeja (denegando `403` sin rol/2FA)

### Requirement: Hub de seguimiento del becario y selector de becas

La ruta `/seguimiento` MUST reemplazar el placeholder por un hub accesible a `Postulante` y `Becario`. Si es `Becario`, MUST cargar `GET /api/seguimiento/mi-beca`, permitir elegir beca y enlazar a reportes, permanencia, renovaciones, pausas y mis desembolsos; si solo es `Postulante`, MUST mostrar un `EstadoVacio` sin llamar a la API.

#### Scenario: Hub del becario con enlaces y selector

- **WHEN** un `Becario` con una o más becas abre `/seguimiento`
- **THEN** se muestra el resumen de la beca seleccionada (`estado`, `periodoActual`), el selector de becas (si hay varias) y los accesos directos a Área 4 y Área 5

#### Scenario: Vista informativa para Postulante sin beca

- **WHEN** un usuario con solo rol `Postulante` abre `/seguimiento`
- **THEN** se muestra un `EstadoVacio` informativo con enlaces a `/postulacion` y `/programas/mi-oferta`, sin invocar `/api/seguimiento/mi-beca`

### Requirement: Línea de tiempo de mi beca y descarga de documentos del becario (HU-61)

En `/seguimiento`, el componente `LineaDeTiempoDeBeca` MUST mostrar al `Becario` la cronología de la beca seleccionada con filtros por `tipo` y `periodo`, `proximoPaso` cuando exista, aviso si `vistaParcial` es verdadero y descarga autenticada de documentos vía `Blob`.

#### Scenario: Filtros y descarga autenticada de documentos

- **WHEN** el `Becario` filtra por `tipo` o `periodo` o descarga un documento de un hito
- **THEN** la UI consulta `/api/seguimiento/mi-beca/linea-de-tiempo` con los filtros y descarga el documento mediante `fetch` con `Authorization` sin exponer el token en la URL

### Requirement: Línea de tiempo institucional de beca con filtros y vista parcial (HU-61)

La ruta `/seguimiento/becas/[becaId]/linea-de-tiempo` MUST exigir 2FA a `Coordinador`, `Direccion` y `AdministradorFinanciero`, mostrar `actor` y `justificacion` cuando el backend los envíe, alertar ante `vistaParcial: true` y mostrar botones de descarga solo cuando `hito.documentos` no esté vacío.

#### Scenario: Consulta institucional y vista parcial

- **WHEN** un usuario autorizado con 2FA abre `/seguimiento/becas/[becaId]/linea-de-tiempo` y el backend responde `vistaParcial: true`
- **THEN** se muestra una `Alerta` con `aviso` sin ocultar los hitos locales, mostrando `actor`, `justificacion` y botones de descarga únicamente para los documentos devueltos

### Requirement: Configuración de recordatorios y avisos en el portal
El portal MUST ofrecer al Coordinador del programa y a la Dirección, en `/comunicaciones/recordatorios`, la consulta y el cambio de los días de antelación de los recordatorios, las horas de aviso al comité y los días hábiles sin respuesta de las consultas de un programa, indicando cuándo rige cada cambio. (HU-63 FA-2, HU-64 FA-4, HU-66 FA-1)

#### Scenario: Cambio de antelaciones
- **GIVEN** el Coordinador de un programa en la pantalla
- **WHEN** guarda los días 10 y 2
- **THEN** el portal confirma que rigen desde mañana y muestra las antelaciones de hoy sin cambio

#### Scenario: Valor fuera de rango
- **GIVEN** la Dirección en la pantalla
- **WHEN** escribe 800 horas de aviso al comité
- **THEN** el portal explica el rango permitido y no envía el cambio

#### Scenario: Programa fuera del alcance
- **GIVEN** un Coordinador que no cubre el programa elegido
- **WHEN** se carga la política
- **THEN** ve que no tiene permiso y no puede cambiar nada

### Requirement: Alineación de roles del portal con Keycloak sin rol fantasma Auditor

`RolAscenso`, `ROLES_CONOCIDOS`, `ROLES_DEL_PERSONAL`, `ETIQUETAS_ROL`, `USUARIOS_DE_PRUEBA` y `NAVEGACION` en `src/Web` MUST limitarse a los 6 roles humanos oficiales de Keycloak (`Postulante`, `Becario`, `Coordinador`, `MiembroDelComite`, `Direccion`, `AdministradorFinanciero`), excluyendo el rol `"Auditor"`.

#### Scenario: Ausencia total de Auditor en configuración y menú

- **WHEN** se inspeccionan `RolAscenso`, `USUARIOS_DE_PRUEBA`, `NAVEGACION`, `ROLES_DEL_PERSONAL` y `ETIQUETAS_ROL`
- **THEN** no existe `"Auditor"` ni `prueba-auditor`, y la entrada `comunicaciones` queda restringida a `["Direccion"]`

#### Scenario: Descarte de roles desconocidos en PKCE

- **WHEN** un JWT de Keycloak incluye `"Auditor"` u otro rol ajeno al catálogo oficial en `realm_access.roles`
- **THEN** `keycloakPkce` ignora ese rol y conserva únicamente los roles oficiales válidos

### Requirement: Dependencias completas del contenedor web en Docker Compose

El servicio `web` en `docker-compose.yml` MUST recibir `NEXT_PUBLIC_ADMINISTRACION_API_URL` en `build.args` apuntando al Gateway (`http://localhost:${GATEWAY_PORT:-5000}`) y declarar `gateway`, `comunicaciones`, `reporteria` y `administracion` en `depends_on`, manteniendo la validez de `docker compose config --quiet`.

#### Scenario: Configuración válida del servicio web en Compose

- **WHEN** se ejecuta `docker compose config --quiet` y se revisa el bloque `services.web`
- **THEN** `build.args` define `NEXT_PUBLIC_ADMINISTRACION_API_URL` con respaldo `http://localhost:${GATEWAY_PORT:-5000}` y `depends_on` incluye `gateway`, `comunicaciones`, `reporteria` y `administracion`

### Requirement: Consumo unificado del API Gateway desde el portal en Docker Compose

En `docker-compose.yml`, el servicio `web` MUST apuntar al Gateway tanto las variables `NEXT_PUBLIC_*` del navegador (`NEXT_PUBLIC_API_URL`, `NEXT_PUBLIC_COMUNICACIONES_API_URL`, `NEXT_PUBLIC_REPORTERIA_API_URL`, `NEXT_PUBLIC_ADMINISTRACION_API_URL` a `http://localhost:${GATEWAY_PORT:-5000}`) como las URLs de rewrites SSR (`POSTULACIONES_API_URL` a `http://gateway:8080/api/postulaciones` y `PROGRAMAS_API_URL`, `DESEMBOLSOS_API_URL`, `GESTION_BECAS_API_URL` a `http://gateway:8080`).

#### Scenario: Build y entorno del servicio web en Compose apuntan al Gateway

- **WHEN** se inspecciona `services.web` en `docker-compose.yml` y se ejecuta `docker compose config --quiet`
- **THEN** las 4 variables `NEXT_PUBLIC_*` usan `http://localhost:${GATEWAY_PORT:-5000}`, `POSTULACIONES_API_URL` usa `http://gateway:8080/api/postulaciones`, y `PROGRAMAS_API_URL`, `DESEMBOLSOS_API_URL` y `GESTION_BECAS_API_URL` usan `http://gateway:8080`

#### Scenario: Fallbacks locales se preservan fuera de Compose

- **WHEN** el portal se ejecuta localmente sin definir las variables de entorno del Gateway
- **THEN** `next.config.ts` y los módulos de configuración conservan sus URLs locales por defecto hacia cada microservicio

### Requirement: Búsqueda de postulantes en HU-79 sobre ruta pública

`conflictosApi.ts` y `next.config.ts` MUST usar `/api/postulaciones/postulantes/buscar` en lugar de `/api/postulaciones/internos/postulantes/buscar` para evitar que el navegador invoque una ruta interna bloqueada por el Gateway.

#### Scenario: Cliente de conflictos solicita la ruta pública de búsqueda

- **WHEN** `crearApiDeConflictos` ejecuta `buscarPostulantes(" V-123 ")`
- **THEN** solicita `/api/postulaciones/postulantes/buscar?termino=V-123` sin llamar a `/internos/`

#### Scenario: Rewrite de Next.js enruta la búsqueda pública al destino de Postulaciones

- **WHEN** Next.js resuelve el rewrite para `/api/postulaciones/postulantes/buscar`
- **THEN** reenvía la ruta a `${POSTULACIONES_API_URL}/postulantes/buscar`

### Requirement: Estabilidad de hooks de datos ante renovación silenciosa de JWT

Los hooks de acceso a datos de Programas, Desembolsos, Seguimiento, Comunicaciones, Reportería e Identidad MUST memoizar sus fuentes usando la identidad de sesión (`id`, `roles`, `programas`, `conSegundoFactor`, `esJefaturaDelComite`) y `obtenerTokenVigente`, sin recrear la fuente cuando únicamente cambia el texto del JWT.

#### Scenario: Renovación del JWT no recrea la fuente HTTP

- **WHEN** `AuthContext` actualiza `usuario.token` manteniendo el mismo `id`, `roles`, `programas`, `conSegundoFactor` y `esJefaturaDelComite`
- **THEN** la referencia de la fuente devuelta por `useFuenteDeProgramas`, `useFuenteDeDesembolsos`, `useFuenteDeSeguimiento`, `useFuenteDeComunicaciones`, `useFuenteDeReporteria` y `useClienteDeAdministracion` permanece idéntica

#### Scenario: Cambio de identidad o roles sí recrea la fuente HTTP

- **WHEN** cambia el `id` del usuario, sus `roles`, `programas`, `conSegundoFactor` o `esJefaturaDelComite`
- **THEN** el hook genera una nueva fuente vinculada a la identidad actualizada

### Requirement: Renovación automática de token en descargas y subidas multipart

`ClienteHttp` MUST exponer `obtenerRespuesta` reutilizando renovación de token, `X-Correlation-Id`, traducción de errores y manejo de `401`. Los adaptadores de Programas, Comunicaciones y Reportería MUST enviar sus descargas y subidas multipart a través de `ClienteHttp` en lugar de usar `fetch` directo.

#### Scenario: Descarga autenticada renueva el JWT antes de invocar al servidor

- **WHEN** el usuario descarga un documento de Programas, un adjunto de Comunicaciones o un reporte de Reportería con un token próximo a vencer
- **THEN** `ClienteHttp.obtenerRespuesta` solicita el token vigente al interceptor de sesión, envía `Authorization: Bearer <token-renovado>` y `X-Correlation-Id`, y devuelve la respuesta binaria sin fallar con `401`

#### Scenario: Subida multipart de Programas usa la tubería centralizada

- **WHEN** `fuenteHttpDeProgramas` sube un convenio o un compromiso firmado como `FormData`
- **THEN** envía la petición mediante `ClienteHttp` conservando `Authorization` actualizado y `X-Correlation-Id`, sin forzar cabecera `Content-Type: application/json`

### Requirement: Renovación de token y estabilidad en conexiones SignalR

El adaptador `canalSignalR` MUST aceptar un proveedor de token asíncrono en `accessTokenFactory`. Los hooks `useEventoEnVivo` y `useEventoDeIndicadores` MUST depender de la identidad de sesión y pasar `obtenerTokenVigente` para evitar reconexiones forzadas al renovarse el JWT.

#### Scenario: Renovación silenciosa no reinicia la suscripción SignalR

- **WHEN** el JWT de la sesión se renueva sin cambiar la identidad ni los roles del usuario
- **THEN** los hooks de Comunicaciones y Reportería conservan la conexión activa sin ejecutar `detener()` ni reabrir el hub

#### Scenario: Reconexión SignalR solicita token vigente asíncrono

- **WHEN** `accessTokenFactory` es invocado por SignalR tras una caída de red o al conectar
- **THEN** espera y devuelve el resultado de `obtenerTokenVigente()`

### Requirement: Manejo unificado de sesión expirada respetando segundo factor

Al recibir un HTTP `401` en una llamada autenticada, el interceptor de sesión conectado por `AuthContext` MUST expirar la sesión local mostrando el aviso de sesión expirada en `/login`, salvo cuando el código sea `Sesion.SegundoFactorRequerido` (HU-74 FA-3), en cuyo caso la sesión permanece abierta.

#### Scenario: Error 401 por token vencido expira la sesión local sin logout abrupto

- **WHEN** cualquiera de las áreas protegidas recibe HTTP `401` sin código `Sesion.SegundoFactorRequerido`
- **THEN** se limpia la sesión del portal y `sesionExpirada` pasa a `true` para mostrar la alerta en `/login`, sin disparar el logout completo en Keycloak

#### Scenario: Error 401 por falta de segundo factor conserva la sesión

- **WHEN** una petición a Administración recibe HTTP `401` con código `Sesion.SegundoFactorRequerido`
- **THEN** el interceptor no expira ni cierra la sesión y propaga el `ErrorDeApi` a la pantalla correspondiente

### Requirement: Selector de archivo accesible y unificado en formularios del portal

El portal MUST ofrecer el componente compartido `<SelectorDeArchivo>` y delegar en él desde `<Campo type="file">` para reemplazar los controles nativos crudos. El selector MUST conservar un `<input type="file">` accesible compatible con `FormData`, mostrar nombre y tamaño del archivo elegido y permitir quitar la selección.

#### Scenario: Campo de tipo archivo delega al selector estilizado

- **WHEN** una pantalla renderiza `<Campo id="..." etiqueta="..." type="file" accept="..." />`
- **THEN** muestra el botón estilizado del sistema de diseño, el texto *"Ningún archivo seleccionado"* y mantiene el `<input type="file">` asociado a la etiqueta mediante `htmlFor`/`id`

#### Scenario: Selección y limpieza de archivo mantienen compatibilidad con FormData

- **WHEN** el usuario selecciona un archivo y luego pulsa *"Quitar"*
- **THEN** al seleccionar se muestra el nombre y tamaño legible del archivo junto al botón *"Quitar"*, el `<input>` conserva el archivo para `FormData`, y al pulsar *"Quitar"* se limpia la selección y vuelve el texto *"Ningún archivo seleccionado"*

### Requirement: Período académico dinámico y buscador rápido en el shell del portal

El shell autenticado del portal MUST mostrar el período académico actual consultado desde `/api/calendario/periodo-actual` (actualizado al avanzar el calendario) y ofrecer en la barra superior un buscador que filtre y navegue a las secciones permitidas para el rol. El menú lateral MUST ser fijo con scroll vertical en escritorio y priorizar el distintivo `Becario`.

#### Scenario: Período académico refleja el backend y se actualiza en vivo

- **WHEN** `PeriodoActualDelPortal` monta o recibe el evento `ascenso:calendario-actualizado`
- **THEN** consulta `/api/calendario/periodo-actual` y muestra el código vigente devuelto por Administración

#### Scenario: Buscador del topbar filtra secciones permitidas y navega con Enter

- **WHEN** el usuario escribe `"ranking"` en el buscador y pulsa `Enter`
- **THEN** muestra `"Ranking y casos límite"` en la lista de resultados y navega a su ruta; si no hay coincidencias muestra `"Sin secciones coincidentes"` y `Escape` limpia la búsqueda

#### Scenario: Sidebar fijo con scroll y prioridad de rol Becario

- **WHEN** un usuario con roles `["Postulante", "Becario"]` renderiza el portal
- **THEN** el distintivo muestra `Becario`, el contenedor del menú lateral tiene `overflow-y-auto` y el `<aside>` aplica posicionamiento fijo en escritorio

### Requirement: Descargas de postulaciones sin pérdida de sesión y campana sincronizada

Las descargas de documentos en `DocumentosDeSoporte` y `BandejaDeVerificacion` MUST abrirse en una nueva pestaña con `noopener,noreferrer` sin navegar fuera del portal. `CampanaDeNotificaciones` MUST refrescar el contador de no leídas cuando `CentroDeNotificaciones` marca una notificación como leída.

#### Scenario: Descarga documental preserva la sesión en memoria

- **WHEN** el usuario descarga un archivo desde `DocumentosDeSoporte` o `BandejaDeVerificacion`
- **THEN** se invoca `window.open` con `"_blank"` y `"noopener,noreferrer"` sin llamar a `window.location.assign`

#### Scenario: Marcar notificación como leída actualiza la campana

- **WHEN** `CentroDeNotificaciones` completa `marcarLeida` o se despacha `ascenso:notificaciones-actualizadas`
- **THEN** `CampanaDeNotificaciones` vuelve a consultar `misNotificaciones(1, 1)` y actualiza o oculta el contador rojo

### Requirement: Páginas de error y ruta no encontrada en español y retorno post-login

El portal MUST ofrecer páginas personalizadas en español para rutas no encontradas (`not-found.tsx`) y errores de ejecución (`error.tsx`). `GuardiaDeRuta` MUST guardar la ruta interna segura antes de redirigir a `/login`, y `/login` MUST redirigir allí una sola vez tras autenticarse.

#### Scenario: Ruta de retorno segura valida destino y se consume una sola vez

- **WHEN** se guarda `/evaluacion/ranking` y luego se consume tras el login
- **THEN** devuelve `/evaluacion/ranking` la primera vez y `null` en lecturas siguientes, mientras que `//evil.com`, `https://evil.com` o `/login` se descartan

#### Scenario: Páginas 404 y error muestran mensajes en español

- **WHEN** se renderiza `not-found.tsx` o `error.tsx`
- **THEN** muestran la marca ASCENSO, un mensaje claro en español y acciones para volver al inicio o reintentar

### Requirement: Consistencia visual de inicio, guardia 2FA, modales con scroll y formularios de postulación

La pantalla `/inicio` MUST mostrar etiquetas legibles de roles y áreas en lugar de identificadores técnicos o URLs. `GuardiaDeRuta` MUST usar un mensaje de 2FA general con enlace a `/inicio`. `Modal` MUST soportar scroll interno y cierre por clic en el fondo, y `BandejaDeVerificacion`/`RetiroDePostulacion` MUST usar `<Campo>`.

#### Scenario: Modal largo permite scroll y cierra al hacer clic en el fondo

- **WHEN** se abre un `<Modal>` y el usuario pulsa sobre el fondo semitransparente
- **THEN** el diálogo tiene altura máxima con scroll interno en el cuerpo y se ejecuta `onCerrar` sin cerrarse al pulsar dentro del contenido

#### Scenario: Guardia 2FA y pantalla de inicio usan textos humanos

- **WHEN** se muestra `AccesoDenegado` por falta de 2FA o se abre `/inicio`
- **THEN** el aviso de 2FA no queda restringido al módulo de Evaluación, incluye el enlace *"Volver al inicio"*, y `/inicio` muestra etiquetas legibles de rol y área
