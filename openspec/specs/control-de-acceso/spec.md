# control-de-acceso Specification

## Purpose

Decidir en el servidor cada operación y dato según permiso, alcance y conflictos de interés (Área 7, HU-77).

## Requirements

### Requirement: Verificación en el servidor en cada operación
En cada operación, el sistema MUST verificar en el servidor la sesión, el segundo factor si el tipo lo exige, el permiso del tipo de usuario para esa operación y el alcance sobre el programa del dato; si falta cualquiera, MUST rechazarla aunque la interfaz no muestre el botón. (RD-23, HU-77 pasos 1 a 4 y 6, CA-77.2)

#### Scenario: CA-77.2 Llamada directa sin permiso
- **GIVEN** un Miembro del comité
- **WHEN** llama directamente al servicio de confirmar desembolsos
- **THEN** el servidor lo rechaza aunque la pantalla no muestre el botón

#### Scenario: Operación permitida
- **GIVEN** un Coordinador con el permiso verificar postulaciones y alcance en el programa A
- **WHEN** verifica una postulación del programa A
- **THEN** la operación se ejecuta

### Requirement: Sesión vencida o inválida
Si la sesión está vencida o es inválida, el sistema MUST rechazar la operación y pedir iniciar sesión. (HU-77 FA-1)

#### Scenario: FA-1 Token vencido
- **GIVEN** un Coordinador cuya sesión venció
- **WHEN** intenta abrir un expediente
- **THEN** el sistema rechaza la operación y le pide iniciar sesión

### Requirement: Solo datos propios para postulantes y becarios
Para Postulantes y Becarios, el sistema MUST verificar que el dato solicitado sea propio y MUST rechazar cualquier dato ajeno, registrando AccesoDenegado. (HU-77 FA-3, CA-77.1)

#### Scenario: CA-77.1 Calendario de otra beca
- **GIVEN** un Becario
- **WHEN** pide por URL el calendario de desembolsos de otra beca
- **THEN** el servidor lo rechaza
- **AND** registra AccesoDenegado

### Requirement: Respuesta uniforme al denegar
Al denegar por falta de permiso, por estar fuera de alcance o por ser un dato ajeno, el sistema MUST responder "No tiene permiso para esta operación" sin revelar si el dato existe, y MUST registrar AccesoDenegado cuando se trate de datos sensibles u operaciones restringidas. (HU-77 FA-2, FA-3, CA-77.4)

#### Scenario: CA-77.4 Inexistente frente a otro programa
- **GIVEN** un identificador inexistente y uno de una postulación de otro programa
- **WHEN** un Coordinador los pide
- **THEN** recibe la misma respuesta en ambos casos

#### Scenario: FA-2 Sin permiso
- **GIVEN** un Administrador financiero sin el permiso revocar becas
- **WHEN** intenta revocar una beca
- **THEN** recibe "No tiene permiso para esta operación"
- **AND** se registra AccesoDenegado

### Requirement: Datos socioeconómicos protegidos
El sistema MUST entregar los datos socioeconómicos y los documentos del expediente solo al propio postulante y a quien tenga el permiso de verlos y alcance en el programa; a los demás MUST entregarles la postulación sin esos campos. (RD-25, HU-77 paso 5, CA-77.3)

#### Scenario: CA-77.3 Usuario de reportería
- **GIVEN** un usuario sin el permiso ver datos socioeconómicos
- **WHEN** consulta una postulación de su alcance
- **THEN** no recibe los datos socioeconómicos ni los documentos

### Requirement: Puntuaciones de otros evaluadores
El sistema MUST entregar a un evaluador solo su propia evaluación de una postulación y MUST NOT entregarle los puntajes de los demás evaluadores. (RN-25, RF-37, CA-77.7)

#### Scenario: CA-77.7 Evaluador asignado
- **GIVEN** un evaluador asignado a una postulación que ya tiene otra evaluación enviada
- **WHEN** consulta la postulación o llama al servicio de evaluaciones
- **THEN** solo recibe su propia evaluación y no los puntajes de los demás

### Requirement: Finanzas no modifica rúbricas
El sistema MUST rechazar en el servidor cualquier intento de un Administrador financiero de crear o modificar una rúbrica, por la interfaz o por el servicio. (RN-25, RF-37, CA-77.8)

#### Scenario: CA-77.8 Administrador financiero y rúbrica
- **GIVEN** un Administrador financiero
- **WHEN** intenta crear o modificar una rúbrica por el servicio
- **THEN** el servidor lo rechaza

### Requirement: Conflicto de interés como fuera de alcance
Si el usuario tiene un conflicto de interés declarado con el postulante, el sistema MUST tratar su postulación, su beca y su expediente como fuera de su alcance y responder como ante un dato fuera de alcance. (RN-02, HU-77 FA-5, CA-77.6)

#### Scenario: CA-77.6 Coordinador con conflicto
- **GIVEN** un Coordinador con conflicto declarado con un postulante de su programa
- **WHEN** abre la postulación de ese postulante
- **THEN** el sistema la rechaza con la respuesta uniforme

### Requirement: Alerta por intentos repetidos
Si un usuario acumula 10 accesos denegados en 10 minutos, el sistema MUST avisar a la Dirección. (HU-77 FA-4, CA-77.5)

#### Scenario: CA-77.5 Diez accesos denegados
- **GIVEN** un usuario que acumula 10 accesos denegados en 10 minutos
- **WHEN** se registra el décimo
- **THEN** la Dirección recibe un aviso

### Requirement: Validación de emisor JWT interno y público en el Área 6
Cuando se configure un emisor público (`COMUNICACIONES_KEYCLOAK_ISSUER`, `REPORTERIA_KEYCLOAK_ISSUER` o `KEYCLOAK_ISSUER`), `Ascenso.Comunicaciones` y `Ascenso.Reporteria` MUST aceptar únicamente el emisor interno de `Authority` y ese emisor público exacto mediante `ValidIssuers`, manteniendo la validación de firma JWKS, audiencia y vencimiento. Sin emisor público configurado, MUST aceptar solo el emisor interno. (RF-37, RNF seguridad)

#### Scenario: Emisor público configurado por variable propia
- **GIVEN** `COMUNICACIONES_KEYCLOAK_ISSUER` o `REPORTERIA_KEYCLOAK_ISSUER` definido con barra final
- **WHEN** se construyen las opciones `JwtBearerOptions` del servicio correspondiente
- **THEN** `TokenValidationParameters.ValidIssuers` contiene exactamente el emisor interno y el emisor público normalizado sin barra final

#### Scenario: Respaldo con variable común KEYCLOAK_ISSUER
- **GIVEN** solo la variable `KEYCLOAK_ISSUER` definida en la configuración
- **WHEN** se construyen las opciones `JwtBearerOptions`
- **THEN** `ValidIssuers` contiene el emisor interno y el público, deduplicados si ambos coinciden

#### Scenario: Sin emisor público configurado
- **GIVEN** no se definió ninguna variable de emisor público
- **WHEN** se construyen las opciones `JwtBearerOptions`
- **THEN** `Authority` apunta al emisor interno y `ValidIssuers` permanece nulo

### Requirement: Autorización dinámica por permiso y alcance en Comunicaciones
`ConsultasController` y `PoliticaDeComunicacionController` MUST aceptar personal con rol `PersonalInterno` y segundo factor (`PoliticaPersonal`) y decidir cada operación consultando `IAutorizacion` por permiso (`ResponderConsultas`, `ConfigurarComunicacionesDelPrograma`), alcance y conflictos/alternos, sin caché local. Ante fallo MUST responder `503`; `Autorizacion:UsarSimulado` MUST rechazarse fuera de `Development`. (HU-76, HU-77, RD-23)

#### Scenario: Tipo personalizado PersonalInterno opera solo dentro de su alcance
- **GIVEN** un usuario con rol `PersonalInterno` y segundo factor al que `IAutorizacion` le otorga `ConfigurarComunicacionesDelPrograma` y `ResponderConsultas` solo en el programa A
- **WHEN** consulta o modifica la política y la bandeja de consultas del programa A y luego intenta operar en el programa B
- **THEN** las operaciones en el programa A se permiten y las del programa B se rechazan con `403`

#### Scenario: Revocación de permiso aplica en la siguiente operación
- **GIVEN** un usuario que tenía `ConfigurarComunicacionesDelPrograma` o `ResponderConsultas`
- **WHEN** `IAutorizacion` deja de devolver ese permiso o desactiva la cuenta
- **THEN** la siguiente operación en `PoliticaDeComunicacionController` o `ConsultasController` se rechaza con `403` sin esperar nueva sesión

#### Scenario: AdministradorFinanciero atiende únicamente consultas derivadas
- **GIVEN** un usuario con tipo `AdministradorFinanciero` y permiso `ResponderConsultas`
- **WHEN** consulta su bandeja o intenta responder una consulta no derivada y una derivada a `AdministradorFinanciero`
- **THEN** solo ve y responde la consulta derivada y no puede re-derivarla

#### Scenario: Servicio de autorización no disponible responde 503 y simulado se rechaza fuera de Development
- **GIVEN** un fallo o timeout de `IAutorizacion`, o una configuración con `Autorizacion:UsarSimulado=true` en `Production`
- **WHEN** se invoca un endpoint protegido de políticas o consultas, o arranca la API en `Production`
- **THEN** la petición responde `503 Integracion.AutorizacionNoDisponible` y el arranque fuera de `Development` lanza excepción

### Requirement: ValidIssuers interno y público, autorización dinámica y proyección CA-77.3 en Postulaciones

The system MUST validate both internal and public JWT issuers via `ValidIssuers` with default audience `postulaciones-api`, authorize internal personnel dynamically against Area 7 (`IAutorizacion`, fail-closed 503), and omit socioeconomic fields from `GET /postulantes/{id}` unless `VerDatosSocioeconomicos` and program scope apply (CA-77.3).

#### Scenario: ValidIssuers acepta emisor interno y público con audiencia postulaciones-api
- **WHEN** llega una petición con JWT firmado para `KEYCLOAK_AUTHORITY` o `POSTULACIONES_KEYCLOAK_ISSUER` y audiencia `postulaciones-api`
- **THEN** la autenticación acepta ambos emisores y rechaza con `401` cualquier emisor tercero

#### Scenario: GET /postulantes/{id} omite datos socioeconómicos sin permiso VerDatosSocioeconomicos o fuera de alcance (CA-77.3)
- **WHEN** personal con 2FA consulta `GET /postulantes/{id}` sin permiso `VerDatosSocioeconomicos` (p. ej. `AdministradorFinanciero`, `Direccion` o tipo personalizado) o fuera de su alcance de programa
- **THEN** responde `200` con `ingresoFamiliar = null` e `integrantes = null`; solo incluye valores reales cuando el usuario posee `VerDatosSocioeconomicos` y alcance sobre una postulación enviada

#### Scenario: Usuario desactivado o servicio de autorización indisponible falla cerrado con 403 o 503
- **WHEN** `IAutorizacion` indica usuario inactivo/sin permiso o el servicio del Área 7 no responde
- **THEN** la operación responde `403` si está inactivo o sin permiso, y `503` si Área 7 está indisponible

### Requirement: Autorización dinámica por permisos D-A7-08 y 2FA en Evaluación
`Ascenso.Evaluacion` MUST verificar permisos del catálogo D-A7-08 y alcance de programa contra `IAutorizacion` sin caché entre solicitudes, exigiendo segundo factor (`amr=otp`) al personal interno (incluyendo `PersonalInterno`). Si `IAutorizacion` no está disponible, MUST responder `503` (fail-closed) y `403` si el usuario está inactivo o carece de permiso o alcance.

#### Scenario: Revocación o cambio de alcance en caliente
- **GIVEN** un usuario con sesión válida y 2FA cuyos permisos o programas se modifican en Administración
- **WHEN** realiza la siguiente solicitud sobre Evaluación con el mismo JWT
- **THEN** Evaluación refleja el cambio de inmediato y deniega con `403` si perdió el permiso o el alcance

#### Scenario: Fail-closed ante indisponibilidad de autorización
- **GIVEN** que `IAutorizacion` no está disponible o falla con timeout o `5xx`
- **WHEN** un usuario autenticado ejecuta una operación protegida de Evaluación
- **THEN** la API responde `503 Service Unavailable` sin ejecutar el handler ni modificar datos

### Requirement: Acceso restringido del evaluador a sus evaluaciones asignadas
Un usuario con permiso `EvaluarPostulaciones` MUST acceder y registrar únicamente las evaluaciones donde figura como evaluador asignado; intentar consultar, guardar o enviar la evaluación de otro evaluador o una no asignada MUST rechazarse sin revelar datos ni alterar el estado. (CA-77.7)

#### Scenario: CA-77.7 Intento de acceder o registrar evaluación ajena
- **GIVEN** dos evaluadores A y B y una evaluación asignada únicamente a A
- **WHEN** B intenta consultarla, guardar borrador o enviarla
- **THEN** la API deniega la operación (`404`/`403`) sin exponer datos ni modificar la evaluación de A

### Requirement: Restricción del Administrador financiero sobre rúbricas
Un `AdministradorFinanciero` (aunque tenga 2FA) y cualquier `PersonalInterno` sin el permiso `ConfigurarRubrica` MUST recibir `403 Forbidden` al consultar o modificar rúbricas del ciclo en `Ascenso.Evaluacion`. (CA-77.8)

#### Scenario: CA-77.8 Finanzas intenta consultar o modificar una rúbrica
- **GIVEN** un JWT válido con 2FA de `AdministradorFinanciero` o de `PersonalInterno` con `ProgramarDesembolsos` sin `ConfigurarRubrica`
- **WHEN** invoca `GET` o `PUT` sobre el endpoint de rúbrica
- **THEN** responde `403 Forbidden` sin leer ni modificar la rúbrica

### Requirement: Autorización dinámica por permisos D-A7-08 y 2FA en Programas
`Ascenso.Programas` MUST conservar `[RequiereTipoDeUsuario]` en todo request y validar permisos D-A7-08 y alcance contra `IAutorizacion` sin caché entre solicitudes para personal interno (incluido `PersonalInterno` con 2FA), respondiendo `503` (fail-closed) si `IAutorizacion` no está disponible y `403` si está inactivo o sin permiso.

#### Scenario: PersonalInterno con y sin permiso dinámico
- **GIVEN** un JWT válido con 2FA de `PersonalInterno`
- **WHEN** ejecuta una operación en Programas con el permiso requerido y luego tras revocárselo
- **THEN** la primera solicitud se permite y la siguiente se deniega con `403` sin requerir nuevo JWT

#### Scenario: Fail-closed ante indisponibilidad de autorización
- **GIVEN** que `IAutorizacion` no está disponible o falla
- **WHEN** un usuario interno autenticado ejecuta una operación protegida en Programas
- **THEN** la API responde `503 Service Unavailable` sin ejecutar el handler

### Requirement: Autenticación M2M de Desembolsos hacia Administración
`Ascenso.Desembolsos` MUST adjuntar JWT `client_credentials` (`DESEMBOLSOS_IDENTIDAD_CLIENT_ID` y `DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET`) al invocar `/api/identidad/otp/emitir`, `/api/identidad/otp/validar` y `/internos/autorizacion/contexto/{usuarioId}` en Administración. No MUST reintentar `emitir` ni `validar` y MUST mapear `401`/`403` a `Otp.ServicioNoDisponible`.

#### Scenario: Emisión y validación OTP con token M2M y rechazo 401/403
- **GIVEN** credenciales `DESEMBOLSOS_IDENTIDAD_CLIENT_ID` y `DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET` configuradas
- **WHEN** `ServicioOtpIdentidad` invoca `emitir` o `validar`
- **THEN** adjunta `Authorization: Bearer` obtenido de Keycloak sin reintentar la llamada
- **AND** si Administración responde `401` o `403`, devuelve `Otp.ServicioNoDisponible` y nunca `Otp.Incorrecto`

#### Scenario: Consultas de alcance con token M2M
- **GIVEN** credenciales `DESEMBOLSOS_IDENTIDAD_CLIENT_ID` y `DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET` configuradas
- **WHEN** `AlcanceDeProgramasHttp` o `AlcanceDeAlertasHttp` consultan `/internos/autorizacion/contexto/{usuarioId}`
- **THEN** adjuntan el JWT M2M de servicio `desembolsos-identidad`

### Requirement: Autenticación M2M de Gestión de Becas hacia Administración
`Ascenso.GestionDeBecas` MUST adjuntar JWT `client_credentials` (`GESTION_BECAS_IDENTIDAD_CLIENT_ID` y `GESTION_BECAS_IDENTIDAD_CLIENT_SECRET`) al invocar `/api/identidad/otp/emitir` y `/api/identidad/otp/validar` en Administración. No MUST reintentar `emitir` ni `validar` y MUST mapear `401`/`403` a `Otp.ServicioNoDisponible`.

#### Scenario: Emisión y validación OTP con token M2M y rechazo 401/403
- **GIVEN** credenciales `GESTION_BECAS_IDENTIDAD_CLIENT_ID` y `GESTION_BECAS_IDENTIDAD_CLIENT_SECRET` configuradas
- **WHEN** `ServicioOtpIdentidad` invoca `emitir` o `validar`
- **THEN** adjunta `Authorization: Bearer` obtenido de Keycloak sin reintentar la llamada
- **AND** si Administración responde `401` o `403`, devuelve `Otp.ServicioNoDisponible` y nunca `Otp.Incorrecto`

#### Scenario: Sin credenciales M2M se conserva la compatibilidad
- **GIVEN** `GESTION_BECAS_IDENTIDAD_CLIENT_ID` o `GESTION_BECAS_IDENTIDAD_CLIENT_SECRET` vacíos
- **WHEN** `ServicioOtpIdentidad` invoca `emitir` o `validar`
- **THEN** la llamada sale sin cabecera `Authorization` (compatibilidad de transición antes del Change `15`)

### Requirement: Protección M2M obligatoria en las nueve rutas internas restantes de Áreas 6 y 7
All remaining internal routes in `Administracion` (`/internos/autorizacion/*`, `/internos/usuarios/*`, `GET /api/conflictos-de-interes`, `POST /internos/eventos`), `Comunicaciones` (`POST /internos/eventos`), and `Reporteria` (`POST /internos/eventos`) MUST require `PoliticaServicioInterno` without requiring 2FA for service tokens. `/salud`, `/api/calendario/*`, account recovery, and signed donor links SHALL stay anonymous.

#### Scenario: Solicitud sin JWT o con audiencia incorrecta es rechazada
- **WHEN** un cliente invoca cualquiera de las 9 rutas internas sin token JWT, con firma inválida o con audiencia distinta al servicio receptor
- **THEN** el servicio responde `401 Unauthorized` sin ejecutar ni registrar cambios

#### Scenario: Token con rol humano recibe 403 Forbidden
- **WHEN** un usuario autenticado sin rol `Integracion` ni `ServicioInterno` (por ejemplo `Coordinador`, `Postulante` o `Becario`) invoca cualquiera de las 9 rutas internas
- **THEN** el servicio responde `403 Forbidden`

#### Scenario: Cuenta de servicio autorizada opera sin segundo factor
- **WHEN** un servicio con JWT válido, audiencia correcta y rol `Integracion` o `ServicioInterno` (sin `amr=otp`) invoca cualquiera de las 9 rutas internas
- **THEN** el servicio procesa la solicitud preservando los contratos y el registro en bitácora

### Requirement: Envío de JWT M2M en llamadores internos y publicadores de eventos entre áreas
`Postulaciones`, `Evaluacion`, `Programas`, `GestionDeBecas`, `Administracion`, `Comunicaciones`, and `Reporteria` MUST attach OAuth2 `client_credentials` Bearer tokens on outbound calls to `Administracion` and `POST /internos/eventos`, invalidating cached tokens on `401`. `GestionDeBecas` MUST preserve its dedicated `gestion-becas-desembolsos` token when sending events to `Desembolsos`.

#### Scenario: Llamador interno y publicador de eventos adjuntan Bearer e invalidan ante 401
- **WHEN** un servicio consulta `Administracion` o publica un evento hacia `POST /internos/eventos` con credenciales M2M configuradas y recibe `401` en el primer intento
- **THEN** adjunta `Authorization: Bearer`, invalida el token cacheado tras el `401` y obtiene un token nuevo en la siguiente solicitud

### Requirement: Política explícita por rol en los endpoints de personas de las Áreas 6 y 7
Every endpoint of `Comunicaciones`, `Reporteria` and `Administracion` that acts on behalf of a person MUST declare an explicit role policy: `PoliticaSolicitante` (`Postulante`, `Becario`, `BecarioA`) to open, list and write own consultations; `PoliticaUsuarioDelPortal` (`Postulante`, `Becario`, `BecarioA`, `Coordinador`, `MiembroDelComite`, `AdministradorFinanciero`, `Direccion`, `PersonalInterno`) to read, close or download a consultation, to read or mark notifications and to read the session permissions; and `PoliticaBecario` (`Becario`, `BecarioA`) to view, grant or withdraw the presentation consent. The owner rule by `sub` SHALL remain enforced by the use case.

#### Scenario: Solicitud sin token
- **GIVEN** cualquiera de los 13 endpoints listados en el diseño
- **WHEN** se invoca sin JWT
- **THEN** el servicio responde `401 Unauthorized`

#### Scenario: Cuenta de servicio M2M
- **GIVEN** un token válido con rol `Integracion` o `ServicioInterno` y la audiencia del servicio
- **WHEN** invoca cualquiera de los 13 endpoints
- **THEN** el servicio responde `403 Forbidden` sin ejecutar el caso de uso

#### Scenario: Personal intenta abrir una consulta
- **GIVEN** un usuario con rol `Coordinador` y segundo factor
- **WHEN** invoca `POST /api/comunicaciones/consultas`
- **THEN** el servicio responde `403 Forbidden`

#### Scenario: Postulante sin beca intenta decidir el consentimiento
- **GIVEN** un usuario con rol `Postulante` y sin rol `Becario`
- **WHEN** invoca `POST /api/reporteria/becas/{becaId}/consentimiento/otorgamiento`
- **THEN** el servicio responde `403 Forbidden`

#### Scenario: Becario decide sobre una beca ajena
- **GIVEN** un usuario con rol `Becario` que no es titular de la beca
- **WHEN** invoca `POST /api/reporteria/becas/{becaId}/consentimiento/otorgamiento`
- **THEN** el servicio responde `403 Forbidden` por la regla de propietario

#### Scenario: Usuario del portal consulta sus permisos
- **GIVEN** un usuario con rol `Postulante`
- **WHEN** invoca `GET /api/identidad/mis-permisos`
- **THEN** el servicio responde `200 OK` con sus permisos

### Requirement: Matriz canónica de roles, endpoints y menú del portal

El repositorio MUST mantener `docs/seguridad/matriz-roles.md` generado desde los controladores reales de los 8 microservicios, `deploy/keycloak/realm-ascenso.json` y `src/Web/src/shared/auth/navegacionPorRol.ts`, verificando `0` endpoints internos anónimos, `0` endpoints solo `[Authorize]` y documentando los escenarios base `401`/`403` por área.

#### Scenario: Inventario completo sin brechas de autorización

- **WHEN** se audita `docs/seguridad/matriz-roles.md` frente al código fuente de los 8 microservicios
- **THEN** cada endpoint HTTP aparece con su método, ruta, política/rol/permiso y requisito de 2FA, el conteo de endpoints internos anónimos es `0` y el de `solo [Authorize]` es `0`

#### Scenario: Coherencia con Keycloak y menú del portal

- **WHEN** se contrastan los roles de `deploy/keycloak/realm-ascenso.json`, `docs/seguridad/matriz-roles.md` y el menú del portal
- **THEN** solo figuran roles reales vigentes, no existe referencia activa al rol fantasma `"Auditor"` y cada entrada de menú coincide con sus roles autorizados

### Requirement: Los servicios que deciden en su lado informan las denegaciones
Reportería y Comunicaciones MUST informar al servicio de autorización del Área 7 cada acceso que nieguen, con usuario, operación y motivo, para que quede registrado como AccesoDenegado en la bitácora. Si informar falla, la respuesta al usuario MUST seguir siendo el acceso denegado original. (HU-77 FA-2, FA-3, CA-77.4)

#### Scenario: Denegación por falta de permiso en Reportería
- **GIVEN** un Administrador financiero autenticado con dos pasos
- **WHEN** consulta la bitácora
- **THEN** recibe 403 con el mensaje uniforme
- **AND** la bitácora registra AccesoDenegado con el motivo SinPermiso y el servicio Reporteria

#### Scenario: El Área 7 no responde
- **GIVEN** que el servicio de autorización no contesta
- **WHEN** Comunicaciones niega una operación
- **THEN** el usuario recibe igualmente 403 y el fallo queda en el log técnico
