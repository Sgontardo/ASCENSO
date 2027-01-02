# Spec Delta

## ADDED Requirements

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
