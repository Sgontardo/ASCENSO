# identidad-y-acceso Specification

## Purpose

Aprovisiona de forma reproducible el realm de Keycloak de ASCENSO: claims de autorización del portal,
clientes de servicio autenticados y usuarios de demostración, sin secretos ni credenciales
versionadas en el repositorio.

## Requirements

### Requirement: Aprovisionamiento reproducible del realm de Keycloak

El proyecto SHALL versionar la configuración compartida del realm `ascenso` y SHALL proveer un
procedimiento idempotente para aprovisionar sus elementos de demostración, sin usuarios con
contraseñas, secretos ni estados OTP en el repositorio.

#### Scenario: Aprovisionamiento desde un Keycloak vacío

- **WHEN** se importa `deploy/keycloak/realm-ascenso.json` en un Keycloak sin el realm y se ejecuta el
  script de aprovisionamiento
- **THEN** el realm queda con los mappers, clientes y usuarios demo esperados
- **AND** la verificación del aprovisionamiento termina en verde

#### Scenario: Segunda ejecución idempotente

- **WHEN** se ejecuta de nuevo el script sobre un realm ya aprovisionado
- **THEN** no se duplican usuarios ni clientes
- **AND** los roles, atributos y secretos existentes se conservan

### Requirement: Claims de programa y jefatura del portal

El cliente `ascenso-web` SHALL incluir en el token el claim `programas` como arreglo de UUID y el
claim `es_jefatura_del_comite` como booleano cuando el usuario tenga los atributos correspondientes.

#### Scenario: Coordinador con programas a cargo

- **WHEN** un usuario con rol `Coordinador` y atributo `programas` inicia sesión con PKCE y completa
  el segundo factor
- **THEN** el access token contiene `programas` como arreglo y `amr` con `otp`
- **AND** `Ascenso.Evaluacion.Api` acepta el token en un endpoint de coordinador

#### Scenario: Usuario sin programas configurados

- **WHEN** un usuario sin atributo `programas` inicia sesión
- **THEN** el token no incluye programas
- **AND** las operaciones que exigen un programa a cargo se rechazan sin exponer datos

#### Scenario: Jefatura del comité

- **WHEN** un usuario con `es_jefatura_del_comite` inicia sesión
- **THEN** el token incluye el claim booleano
- **AND** el portal habilita la vista de Jefatura del comité

### Requirement: Clientes de servicio autenticados sin secretos versionados

El realm SHALL definir los clientes confidenciales de servicio con cuenta habilitada, rol de realm y
mapper de audiencia. Los secretos SHALL generarse en tiempo de ejecución y SHALL NOT versionarse.

#### Scenario: Token de servicio de Evaluación hacia Programas

- **WHEN** Evaluación solicita un token `client_credentials` con el cliente `evaluacion-programas`
- **THEN** el token contiene el rol `Integracion` y la audiencia `programas-api`
- **AND** Programas acepta la llamada autenticada

#### Scenario: Importación sin secretos

- **WHEN** Keycloak importa `realm-ascenso.json` con los clientes de servicio y sin campo `secret`
- **THEN** el realm queda válido
- **AND** el secreto se obtiene después con el script de aprovisionamiento

### Requirement: Usuarios de demostración sin credenciales versionadas

El script de aprovisionamiento SHALL crear o actualizar los usuarios de demostración con sus roles,
atributos y acciones requeridas, recibiendo las contraseñas en tiempo de ejecución y sin persistirlas
en el repositorio.

#### Scenario: Usuarios de los Flujos 1–3

- **WHEN** se ejecuta el script con una contraseña temporal
- **THEN** `coordinador.demo` tiene rol `Coordinador` y atributo `programas`
- **AND** los evaluadores tienen rol `MiembroDelComite` y atributo `tipoDeMiembro`
- **AND** los usuarios de personal tienen `CONFIGURE_TOTP` como acción requerida
- **AND** el repositorio no contiene contraseñas ni estados OTP

#### Scenario: Reejecución sin duplicados

- **WHEN** se ejecuta otra vez el script de aprovisionamiento
- **THEN** los usuarios y clientes existentes se actualizan sin duplicarse
- **AND** las contraseñas y estados OTP existentes no se sobreescriben sin aviso

### Requirement: Verificación del aprovisionamiento

El proyecto SHALL incluir una verificación que falle con código distinto de cero cuando falte un
mapper, cliente, rol, atributo o usuario esperado.

#### Scenario: Verificación en verde

- **WHEN** se ejecuta la verificación sobre un realm aprovisionado
- **THEN** termina con código 0 y sin faltantes

#### Scenario: Verificación en rojo

- **WHEN** se ejecuta la verificación sobre un realm al que le falta el mapper `programas`
- **THEN** termina con código distinto de cero e informa el elemento faltante

### Requirement: Límites de alcance y seguridad del aprovisionamiento

El change SHALL limitarse a la configuración de Keycloak, scripts y documentación. SHALL NOT modificar
código de microservicios, Dockerfiles de Postulaciones o Web, ni incluir secretos, contraseñas o
estados OTP en el repositorio.

#### Scenario: Revisión del diff

- **WHEN** se revisa el diff del change implementado
- **THEN** solo aparecen `deploy/keycloak/`, `docs/operacion/` y `.env.example`
- **AND** no hay secretos, contraseñas ni cambios de código de microservicios

### Requirement: Catálogo M2M completo de Áreas 4, 6 y 7 y cuentas demo
`deploy/keycloak/realm-ascenso.json` MUST corregir `gestion-becas-desembolsos` (`roles`, `basic`, `client-secret`, `fullScopeAllowed`) e incluir los clientes M2M de Áreas 4, 6 y 7 sin secretos; `aprovisionar-demo.ps1` MUST aprovisionarlos junto a los mappers `becarioId`/`identificacion` y los usuarios demo `finanzas.demo`, `direccion.demo` y `becario.demo`. (RF-37, HU-40, HU-41)

#### Scenario: Realm versionado sin secretos y con clientes M2M válidos
- **GIVEN** `deploy/keycloak/realm-ascenso.json`
- **WHEN** se valida la estructura del JSON
- **THEN** todos los clientes M2M del catálogo §5.2 tienen `serviceAccountsEnabled: true`, `clientAuthenticatorType: "client-secret"`, `fullScopeAllowed: true`, `defaultClientScopes: ["roles", "basic"]`, sus mappers de audiencia y sus `service-account-*` con los roles exactos
- **AND** ningún cliente contiene la propiedad `secret`

#### Scenario: Contexto de autorización devuelve alcance global Todos
- **GIVEN** un usuario interno con `TipoDeAlcance.Todos` o personal base sin alta con `Autorizacion:PermitirPersonalSinAlta=true`
- **WHEN** se consulta `GET /internos/autorizacion/contexto/{usuarioId}`
- **THEN** la respuesta devuelve `"alcance": "Todos"`

### Requirement: Autenticación M2M obligatoria en endpoints internos de OTP
`POST /api/identidad/otp/emitir` and `POST /api/identidad/otp/validar` in `Ascenso.Administracion` MUST require `PoliticaServicioInterno` (roles `Integracion` or `ServicioInterno`, audience `administracion-api`) without requiring 2FA for service tokens. When `ADMINISTRACION_OTP_CLIENTES_PERMITIDOS` is configured, the `azp` claim MUST match one allowed client.

#### Scenario: Solicitud sin token o con audiencia inválida
- **WHEN** un cliente invoca `/api/identidad/otp/emitir` o `/api/identidad/otp/validar` sin JWT o con audiencia distinta de `administracion-api`
- **THEN** Administración responde `401 Unauthorized` sin emitir ni validar códigos OTP

#### Scenario: Rol humano o cliente azp no autorizado
- **WHEN** un token con rol humano o con `azp` fuera de `ADMINISTRACION_OTP_CLIENTES_PERMITIDOS` invoca los endpoints de OTP
- **THEN** Administración responde `403 Forbidden`

#### Scenario: Servicio autorizado emite y valida OTP
- **WHEN** una cuenta de servicio con rol `Integracion`, audiencia `administracion-api` y `azp` permitido invoca emitir y validar OTP
- **THEN** Administración ejecuta la operación conservando los contratos `200`/`400`/`422`/`429`/`503` y sin registrar el código en bitácora

### Requirement: Ampliación del catálogo M2M en Keycloak para Área 5 e integraciones interáreas
`deploy/keycloak/realm-ascenso.json` MUST define the 9 pending M2M clients (`gestion-becas-configuracion-academica`, `gestion-becas-presupuesto`, `gestion-becas-d8`, `postulaciones-administracion`, `evaluacion-administracion`, `programas-administracion`, `programas-comunicaciones`, `gestion-becas-administracion`, `desembolsos-eventos`) without any `secret` property. `aprovisionar-demo.ps1` and `docker-compose.yml` MUST wire them idempotently.

#### Scenario: Clientes M2M versionados sin secretos y aprovisionamiento idempotente
- **WHEN** se valida `deploy/keycloak/realm-ascenso.json` y se analiza `deploy/keycloak/aprovisionar-demo.ps1`
- **THEN** los 9 clientes nuevos tienen `defaultClientScopes: ["roles", "basic"]`, `clientAuthenticatorType: "client-secret"`, `fullScopeAllowed: true`, sus mappers de audiencia, sus cuentas de servicio con rol exacto y cero propiedades `secret`

### Requirement: Clientes M2M de eventos en Keycloak y despliegue Compose sin secretos
`deploy/keycloak/realm-ascenso.json` MUST define the 7 event M2M clients (`postulaciones-eventos`, `evaluacion-eventos`, `programas-eventos`, `gestion-becas-eventos`, `comunicaciones-eventos`, `reporteria-eventos`, `administracion-eventos`) with role `Integracion`, required audiences, and no `secret` property. `aprovisionar-demo.ps1`, `docker-compose.yml`, and `.env.example` MUST wire them without storing secrets.

#### Scenario: Los siete clientes de eventos cumplen el contrato M2M sin secretos
- **WHEN** se valida `deploy/keycloak/realm-ascenso.json`, `deploy/keycloak/aprovisionar-demo.ps1`, `docker-compose.yml` y `.env.example`
- **THEN** los 7 clientes tienen `defaultClientScopes: ["roles", "basic"]`, `clientAuthenticatorType: "client-secret"`, `fullScopeAllowed: true`, sus mappers de audiencia exactos, sus cuentas `service-account-*` con rol `Integracion`, cero propiedades `secret` y variables vacías en `.env.example`
