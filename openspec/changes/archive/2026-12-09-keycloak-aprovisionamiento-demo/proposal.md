# Proposal

## Why

El realm `ascenso` de `deploy/keycloak/` solo trae roles, el cliente público `ascenso-web` y el
cliente administrativo `administracion-admin`. No incluye los claims `programas` y
`es_jefatura_del_comite` que consumen el portal y `Ascenso.Evaluacion.Api`, ni los clientes
confidenciales para las llamadas autenticadas servicio a servicio, ni un procedimiento reproducible
para crear los usuarios de demostración.

Hoy esa configuración se hace a mano en la consola de Keycloak. Eso impide reproducir la demo desde
cero, bloquea la verificación E2E de los Flujos 1–3 del change
`area2-cierre-integraciones-y-contratos` y deja usuarios y secretos fuera de todo control versionado.

### Trazabilidad RF / RNF

- **RF-37:** autenticación servicio a servicio con OAuth2 `client_credentials` y JWT de Keycloak.
- **HU-73 / HU-74:** cuentas del personal y segundo factor (`amr: otp`).
- **HU-75:** roles y permisos de usuarios internos.
- **RNF (Seguridad, Operabilidad y Reproducibilidad):** sin secretos en el repositorio, configuración
  declarativa e idempotente y verificación automatizada del aprovisionamiento.

## What Changes

- Agregar al realm `ascenso` los protocol mappers `programas` y `es_jefatura_del_comite` sobre el
  cliente público `ascenso-web`, sin usuarios ni secretos.
- Agregar los clientes confidenciales de servicio con cuenta de servicio, rol de realm y mapper de
  audiencia: `evaluacion-programas`, `evaluacion-postulaciones`, `programas-evaluacion` y
  `gestion-becas-programas`.
- Incorporar un script idempotente de aprovisionamiento (`deploy/keycloak/aprovisionar-demo.ps1`)
  que crea o actualiza usuarios de demostración, roles, atributos y `CONFIGURE_TOTP`, y obtiene los
  secretos de los clientes hacia `.env` sin versionarlos.
- Incorporar un script de verificación (`deploy/keycloak/verificar-aprovisionamiento.ps1`) que falla
  si falta un mapper, cliente, rol o atributo.
- Documentar el ciclo de vida del realm y el runbook en `docs/operacion/keycloak-demo.md`.
- Documentar en `.env.example` los nombres de las variables nuevas, siempre vacíos.

## Capabilities

### New Capabilities

- `identidad-y-acceso`: aprovisionamiento reproducible del realm de Keycloak, claims de autorización
  del portal y clientes de servicio autenticados.

### Modified Capabilities

<!-- Ninguna: no se modifica el comportamiento de los microservicios. -->

## Impact

- **Artefactos afectados:** `deploy/keycloak/realm-ascenso.json`, `deploy/keycloak/*.ps1`,
  `docs/operacion/keycloak-demo.md` y `.env.example`.
- **Microservicios:** no se modifica código de `Ascenso.Evaluacion`, `Ascenso.Programas`,
  `Ascenso.Postulaciones` ni de ningún otro servicio.
- **Infraestructura:** el realm es un artefacto compartido del Área 7; coordinar el cambio con esa área.
- **Dependencia:** habilita la tarea 7.2 (verificación E2E de Flujos 1–3) de
  `area2-cierre-integraciones-y-contratos`.
- **Seguridad:** los usuarios, contraseñas, estados OTP y secretos de clientes se crean en tiempo de
  ejecución y viven en `.env` o en la base `keycloak`, nunca en el repositorio.
