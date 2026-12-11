# Design

## Context

Keycloak es el proveedor de identidad externo del proyecto. Corre como contenedor `keycloak` y se
importa desde `deploy/keycloak/realm-ascenso.json` con `--import-realm`. El portal usa el cliente
público `ascenso-web` con Authorization Code + PKCE. Cada microservicio valida el JWT contra
`KEYCLOAK_URL`, `KEYCLOAK_REALM` y `KEYCLOAK_AUDIENCIA`, y autoriza por rol y claims.

El realm actual no tiene usuarios humanos, no expone el claim `programas` que exige
`Ascenso.Evaluacion.Api` y no define los clientes de servicio que usan las integraciones autenticadas.
La configuración manual en la consola no es reproducible ni versionada. Ver `proposal.md` para la
motivación y las specs de `identidad-y-acceso` para los requisitos.

## Goals / Non-Goals

**Goals:**

- Versionar la configuración compartida del realm sin usuarios, contraseñas ni secretos.
- Exponer en el token del portal los claims `programas` y `es_jefatura_del_comite`.
- Definir los clientes de servicio con rol y audiencia para `client_credentials`.
- Proveer un aprovisionamiento idempotente de usuarios de demostración.
- Proveer una verificación que falle cuando falte algún elemento.
- Documentar el ciclo de vida del realm y el runbook.

**Non-Goals:**

- No crear usuarios con contraseñas en el repositorio.
- No versionar secretos de clientes ni estados OTP.
- No modificar código de microservicios.
- No agregar Dockerfiles de Postulaciones ni de Web.
- No cambiar `docker-compose.yml`.

## Decisions

### D1. El realm JSON contiene configuración compartida; los usuarios y secretos se crean en runtime

`realm-ascenso.json` incluye únicamente realm, roles, clientes, client scopes, mappers y atributos de
configuración. Los usuarios demo, sus contraseñas, los estados OTP y los secretos de clientes se crean
con un script contra el Keycloak en ejecución.

**Alternativa descartada:** incluir usuarios y secretos en el JSON. Rompe la regla de no versionar
secretos y obliga a regenerar credenciales en cada entorno.

### D2. Mappers del portal

Sobre el client scope dedicado de `ascenso-web`:

- `programas`: `oidc-usermodel-attribute-mapper`, `user.attribute=programas`,
  `claim.name=programas`, `jsonType.label=String`, multivalued, en access token, ID token y userinfo.
- `es_jefatura_del_comite`: `oidc-usermodel-attribute-mapper`,
  `user.attribute=es_jefatura_del_comite`, `claim.name=es_jefatura_del_comite`,
  `jsonType.label=boolean`, en access token e ID token.

`amr` ya existe. No se modifican los audiences existentes ni los flujos del cliente. El portal lee
`programas` como arreglo y `es_jefatura_del_comite` como booleano; `Ascenso.Evaluacion.Api` exige
`programas` para el alcance por programa y `amr: otp` para las políticas de personal.

### D3. Clientes de servicio

Cada cliente es confidencial, con cuenta de servicio, sin flujo de navegador ni direct grants:

| Cliente | Rol de realm | Audiencia |
|---|---|---|
| `evaluacion-programas` | `Integracion` | `programas-api` |
| `evaluacion-postulaciones` | `ServicioInterno` | `postulaciones-api` |
| `programas-evaluacion` | `Integracion` | `evaluacion-api` |
| `gestion-becas-programas` | `Integracion` | `programas-api` |

Los secretos los genera Keycloak o el script de aprovisionamiento y se escriben en `.env`. El JSON
del realm no contiene `secret`. La autorización de cada llamada la sigue validando la API receptora
por rol, audiencia y, cuando aplique, `azp`.

### D4. Aprovisionamiento idempotente

`deploy/keycloak/aprovisionar-demo.ps1` usa `docker compose exec keycloak kcadm.sh` (o la Admin REST
API) y:

- Lee `KEYCLOAK_ADMIN_USER` y `KEYCLOAK_ADMIN_PASSWORD` de `.env`.
- Crea o actualiza los usuarios `coordinador.demo`, `evaluador1.demo`, `evaluador2.demo` y
  `postulante.demo`.
- Asigna roles, atributos (`programas`, `tipoDeMiembro`, `es_jefatura_del_comite`) y
  `emailVerified=true`.
- Agrega `requiredActions=CONFIGURE_TOTP` a los usuarios de personal.
- Recibe la contraseña por parámetro o variable de entorno; nunca la guarda en el repositorio.
- Crea o actualiza los clientes de servicio y escribe los secretos en `.env` solo si faltan.
- No imprime secretos en la salida.

**Alternativa descartada:** un script que recree el realm completo en cada ejecución. Borraría usuarios
y secretos existentes y no sería idempotente.

### D5. Verificación primero

`deploy/keycloak/verificar-aprovisionamiento.ps1` consulta el realm y falla con código distinto de
cero si falta cualquiera de estos elementos:

- mapper `programas`;
- mapper `es_jefatura_del_comite`;
- usuarios demo con sus roles y atributos;
- clientes de servicio con cuenta habilitada;
- roles y audiencias de cada cliente.

El script se escribe antes de completar el aprovisionamiento y se ejecuta primero para confirmar el
fallo inicial. No imprime secretos.

### D6. Ciclo de vida del realm

- `--import-realm` solo aplica si el realm no existe.
- Para reimportar desde cero: `docker compose down -v` y volver a levantar (borra datos).
- Para aplicar cambios sobre un Keycloak existente: ejecutar el script idempotente.
- Para exportar sin secretos: `kc.sh export --realm ascenso --dir /tmp/export` y no copiar usuarios
  ni credenciales al repositorio.

### D7. Seguridad

- Ningún secreto en `realm-ascenso.json`, scripts ni `.env.example`.
- `.env` está ignorado por git.
- El script no escribe secretos en logs.
- Los clientes de servicio no tienen flujo interactivo.

## Risks / Trade-offs

- **[Realm importado solo una vez]** → el script idempotente aplica los cambios sobre el realm
  existente; el runbook documenta `down -v` como opción destructiva.
- **[`Coordinador` exige 2FA]** → los usuarios demo se crean con `CONFIGURE_TOTP`; la demo requiere
  enrolar una app autenticadora.
- **[`programas` debe ser un arreglo]** → el mapper se configura multivalued; la verificación
  comprueba el tipo.
- **[Rotación de secretos]** → el script no sobrescribe un secreto existente en `.env` sin avisar.
- **[Coordinación con Área 7]** → el realm es su artefacto; el proposal lo declara y las tareas
  incluyen revisar el diff con esa área.

## Migration Plan

1. Actualizar `realm-ascenso.json` con mappers y clientes.
2. Agregar los scripts de aprovisionamiento y verificación.
3. Documentar el runbook y `.env.example`.
4. Reimportar el realm desde cero o ejecutar el script sobre el realm actual.
5. Ejecutar la verificación y el login real con 2FA.
6. Verificar el token `client_credentials` de `evaluacion-programas`.
7. Con el entorno listo, completar la tarea 7.2 del change de Área 2.

**Rollback:** al ser configuración aditiva, se pueden eliminar los mappers y clientes nuevos desde la
consola o reimportar el realm anterior. Los cambios en `.env` se revierten eliminando las variables
nuevas. No hay migración de datos de negocio.
