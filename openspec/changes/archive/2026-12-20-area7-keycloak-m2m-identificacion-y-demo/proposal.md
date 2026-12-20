# Proposal — Clientes M2M en Keycloak, propagación de `identificacion` y cuentas demo

## Why

Según `docs/acuerdos/contratos-interareas-areas6-7.md` (§4 y §5) y `src/Desembolsos/CONTRATOS-PENDIENTES.md` (§1), en Keycloak faltan los clientes confidenciales M2M requeridos por las Áreas 4, 6 y 7 y la corrección de scopes de `gestion-becas-desembolsos`; `deploy/keycloak/aprovisionar-demo.ps1` aún no aprovisiona esos clientes ni los mappers `becarioId`/`identificacion` ni las cuentas demo `finanzas.demo`, `direccion.demo` y `becario.demo`. Además, `Ascenso.Administracion` todavía no propaga el atributo `identificacion` hacia Keycloak desde eventos de perfil de `Postulaciones` (ni acepta su sobre legado `nombre`/`datos`), causando que `UsuarioActual.Identificacion` llegue vacío en `Desembolsos` (HU-40/HU-41).

### Trazabilidad RF / RNF

- **RF-37 (HU-73 a HU-77):** identidad y acceso en Keycloak, clientes M2M sin secretos versionados, `alcance: "Todos"` en el contexto de autorización y propagación del atributo `identificacion`.
- **HU-40, HU-41 (contrato Área 4):** claim `identificacion` en el JWT del becario y clientes M2M de Desembolsos, Revisiones y OTP.
- **RNF:** seguridad (cero secretos versionados, `client_credentials` con audiencias y roles exactos, protección de datos personales RD-25) e interoperabilidad.

## What Changes

- Corregir `gestion-becas-desembolsos` y agregar los 14 clientes M2M (y sus `service-account-*` con roles y audiencias exactas) en `deploy/keycloak/realm-ascenso.json`, sin secretos versionados.
- Actualizar `deploy/keycloak/aprovisionar-demo.ps1` para asegurar los 4 mappers en `ascenso-web` (`programas`, `es_jefatura_del_comite`, `becarioId`, `identificacion`), aprovisionar todos los clientes M2M escribiendo secretos solo si faltan en `.env`, y crear de forma idempotente `finanzas.demo@ascenso.test`, `direccion.demo@ascenso.test` y `becario.demo@ascenso.test` (con `becarioId` e `identificacion`).
- Agregar en `.env.example` las variables vacías del catálogo de §5.2 (`COMUNICACIONES_*`, `REPORTERIA_*`, `DESEMBOLSOS_IDENTIDAD_*`, `GESTION_BECAS_IDENTIDAD_*`, `ADMINISTRACION_CALENDARIO_*` y URLs base faltantes).
- En `Ascenso.Administracion`: aceptar también el sobre legado de Postulaciones (`nombre`/`datos`, `actor`, `personaId`, `programaId`) en `EventosInternosController`, implementar `PropagarIdentificacionDeCuenta` + manejador de `PerfilDePostulanteRegistrado`/`PerfilDePostulanteActualizado` (propagando `identificacion` a Keycloak de forma idempotente, preservando `becarioId` y sin exponer el dato en eventos ni bitácora), y agregar pruebas TDD de `alcance: "Todos"` en `/internos/autorizacion/contexto/{usuarioId}`.
- **Transición segura de OTP (§5.4):** `/api/identidad/otp/*` y `/internos/*` de `Administracion` permanecen `[AllowAnonymous]` en este change; se endurecen recién después de los consumidores (`Changes 13` y `14`).

## Capabilities

### New Capabilities
- *(Ninguna.)*

### Modified Capabilities
- `cuentas-y-autenticacion`: propagación idempotente del atributo `identificacion` hacia Keycloak desde eventos de perfil de Postulaciones (soportando sobre común y legado).
- `identidad-y-acceso`: catálogo completo de clientes M2M del contrato (§5.2), corrección de `gestion-becas-desembolsos`, mappers `becarioId`/`identificacion` y usuarios demo adicionales en el aprovisionamiento idempotente.

## Impact

- **Microservicio afectado:** `Ascenso.Administracion` (Api, Application, Infrastructure y tests).
- **Infraestructura afectada:** `deploy/keycloak/realm-ascenso.json`, `deploy/keycloak/aprovisionar-demo.ps1` y `.env.example`.
- **Sin migraciones de BD ni secretos versionados.**
