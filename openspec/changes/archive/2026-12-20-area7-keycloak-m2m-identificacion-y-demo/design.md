# Design — Clientes M2M en Keycloak, propagación de `identificacion` y cuentas demo

## Context

- Contrato de referencia: `docs/acuerdos/contratos-interareas-areas6-7.md` (§4 y §5) y `src/Desembolsos/CONTRATOS-PENDIENTES.md` (§1).
- Archivos inspeccionados:
  - `deploy/keycloak/realm-ascenso.json` (roles existentes: `Postulante`, `Becario`, `Universidad`, `Integracion`, `ServicioInterno`, `Coordinador`, `MiembroDelComite`, `AdministradorFinanciero`, `Direccion`, `PersonalInterno`, `RequiereSegundoFactor`; plantilla M2M: `evaluacion-programas`).
  - `deploy/keycloak/aprovisionar-demo.ps1`.
  - `src/Administracion/Ascenso.Administracion.Api/Controllers/EventosInternosController.cs` (hoy solo lee `Tipo`/`Contenido`).
  - `src/Administracion/Ascenso.Administracion.Application/Cuentas/CasosDeCuentas.cs` y `src/Administracion/Ascenso.Administracion.Infrastructure/Cuentas/AdaptadoresDeCuentas.cs` (mecanismo `EstablecerAtributoAsync` ya usado para `becarioId` en PR #219).
  - `src/Administracion/Ascenso.Administracion.Infrastructure/Autorizacion/AdaptadoresDeAutorizacion.cs`.

## Goals / Non-Goals

**Goals:**
- Completar el catálogo M2M de §5.2 en `realm-ascenso.json` sin secretos.
- Actualizar `aprovisionar-demo.ps1` y `.env.example` (variables vacías).
- Soportar sobre común y legado en `EventosInternosController` de `Administracion` y propagar `identificacion` hacia Keycloak de forma idempotente.
- Cubrir con pruebas TDD (`xUnit + NSubstitute + FluentAssertions`) la propagación de `identificacion`, `"alcance": "Todos"` y la validez del `realm-ascenso.json`.

**Non-Goals:**
- No endurecer todavía `/api/identidad/otp/*` ni `/internos/*` de `Administracion` (siguen `[AllowAnonymous]` hasta los changes de consumidores, §5.4).
- No modificar código de `Postulaciones`, `Desembolsos` ni `GestionDeBecas`.
- No agregar migraciones de BD.

## Decisions

### 1. Clientes M2M en `deploy/keycloak/realm-ascenso.json`
Siguiendo exactamente la estructura de `evaluacion-programas` (`publicClient: false`, `protocol: "openid-connect"`, `clientAuthenticatorType: "client-secret"`, `standardFlowEnabled: false`, `implicitFlowEnabled: false`, `directAccessGrantsEnabled: false`, `serviceAccountsEnabled: true`, `fullScopeAllowed: true`, `defaultClientScopes: ["roles", "basic"]`, sin campo `secret`):
- **Corregir** `gestion-becas-desembolsos` (agregar `clientAuthenticatorType`, `implicitFlowEnabled: false`, `fullScopeAllowed: true`, `defaultClientScopes: ["roles", "basic"]`).
- **Agregar 14 clientes** y sus respectivos `service-account-<clientId>` en `users`:
  1. `desembolsos-programas` — rol `Integracion` — audiencia `programas-api`
  2. `desembolsos-seguimiento` — rol `Integracion` — audiencias `gestion-becas-api`, `seguimiento-api`
  3. `revisiones-programas` — rol `Integracion` — audiencia `programas-api`
  4. `revisiones-gestion-becas` — rol `Integracion` — audiencia `gestion-becas-api`
  5. `revisiones-postulaciones` — rol `ServicioInterno` — audiencia `postulaciones-api`
  6. `programas-gestion-becas` — rol `Integracion` — audiencia `gestion-becas-api`
  7. `comunicaciones-administracion` — rol `ServicioInterno` — audiencia `administracion-api`
  8. `comunicaciones-postulaciones` — rol `ServicioInterno` — audiencia `postulaciones-api`
  9. `comunicaciones-programas` — rol `Integracion` — audiencia `programas-api`
  10. `reporteria-administracion` — rol `ServicioInterno` — audiencia `administracion-api`
  11. `reporteria-auditoria` — rol `Integracion` — audiencias `evaluacion-api`, `programas-api`, `desembolsos-api`
  12. `administracion-calendario` — roles `Integracion`, `ServicioInterno` — audiencias `postulaciones-api`, `programas-api`, `gestion-becas-api`
  13. `desembolsos-identidad` — rol `Integracion` — audiencia `administracion-api`
  14. `gestion-becas-identidad` — rol `Integracion` — audiencia `administracion-api`

### 2. `deploy/keycloak/aprovisionar-demo.ps1`
- Asegurar en `ascenso-web` los 4 mappers existentes en `realm-ascenso.json`: `programas`, `es_jefatura_del_comite`, `becarioId`, `identificacion`.
- Añadir a `$clientesDeServicio` y `$script:VariablesDeSecreto` todos los clientes nuevos + `gestion-becas-desembolsos` (respetando la regla actual: escribir secreto en `.env` solo si la variable falta o está vacía; nunca imprimir secretos).
- Agregar de forma idempotente 3 usuarios demo:
  - `finanzas.demo@ascenso.test` — rol `AdministradorFinanciero`, `CONFIGURE_TOTP`
  - `direccion.demo@ascenso.test` — rol `Direccion`, `CONFIGURE_TOTP`
  - `becario.demo@ascenso.test` — roles `Postulante`, `Becario`, sin TOTP, atributos `becarioId` (UUID determinístico de demo) e `identificacion = "V-20000001"`

### 3. Variables vacías en `.env.example`
Agregar sin valores el bloque de §5.2 de `docs/acuerdos/contratos-interareas-areas6-7.md` (`COMUNICACIONES_*`, `REPORTERIA_*`, `DESEMBOLSOS_IDENTIDAD_*`, `GESTION_BECAS_IDENTIDAD_*`, `ADMINISTRACION_CALENDARIO_*`, y `COMUNICACIONES_ADMINISTRACION_URL`, `COMUNICACIONES_POSTULACIONES_URL`, `COMUNICACIONES_PROGRAMAS_URL`, `AREA1_POSTULACIONES_URL`, `AREA2_EVALUACION_URL`, `AREA4_DESEMBOLSOS_URL`, `AREA5_GESTION_BECAS_URL`, verificando no duplicar las que ya existen).

### 4. Sobre legado y propagación de `identificacion` en `Ascenso.Administracion`
- **`EventosInternosController.cs`:** ampliar `SobreRecibido` con propiedades opcionales `Nombre`, `Datos`, `Actor`, `PersonaId`, `ProgramaId`. Resolver `tipo = sobre.Tipo ?? sobre.Nombre` y `contenido = sobre.Contenido ?? sobre.Datos`. Si el sobre es legado y `Actor` trae valor mientras `contenido` es un objeto sin `actor`/`cuentaId`, fusionar `actor` (o `cuentaId` de respaldo) sin descartar campos existentes.
- **`CasosDeCuentas.cs`:** agregar `public sealed record PropagarIdentificacionDeCuenta(Guid CuentaId, string Identificacion) : IRequest<Result>, IComando;` y su handler, que normaliza espacios, omite si `CuentaId == Guid.Empty` o `Identificacion` está vacía, y llama a `_identidad.EstablecerAtributoAsync(id, "identificacion", identificacion, ct)`. No modifica agregados ni escribe `identificacion` en bitácora ni eventos (RD-25).
- **`AdaptadoresDeCuentas.cs` + `DependencyInjection.cs`:** crear `ManejadorDeIdentificacionDeCuenta : IManejadorDeEventoRecibido` registrado para `PerfilDePostulanteActualizado` y `PerfilDePostulanteRegistrado`. Buscar campos de forma case-insensitive:
  - Cuenta: `cuentaId`, `usuarioId`, `actor` (soporte `{ valor }` / `{ value }`).
  - Identificación: `identificacion`; o si no existe, composición `{tipoIdentificacion}-{numeroIdentificacion}` cuando ambos estén presentes.
  - Si falta cuenta o identificación, devolver `Result.Exito()` (compatibilidad con eventos históricos sin atascar la bandeja).

### 5. Pruebas TDD (`xUnit + NSubstitute + FluentAssertions`)
- Unitarias en `CasosDeCuentasTests.cs` (`PropagarIdentificacionDeCuenta`).
- Integración en `IdentificacionEnKeycloakTests.cs` (sobre común, sobre legado PascalCase, preservación de `becarioId`, idempotencia por `eventoId`, evento sin `identificacion`, error de Keycloak).
- Integración en `Autorizacion/` verificando `"alcance": "Todos"` (usuario dado de alta con `TipoDeAlcance.Todos` y personal base sin alta con `Autorizacion:PermitirPersonalSinAlta=true`).
- Contrato en `Seguridad/RealmKeycloakTests.cs` validando `deploy/keycloak/realm-ascenso.json` (JSON válido, `gestion-becas-desembolsos` corregido, 14 clientes M2M, mappers `becarioId`/`identificacion`, `service-account-*` con roles y cero secretos).

## Authorization Matrix

- `POST /internos/eventos`, `GET /internos/autorizacion/contexto/{usuarioId}` y `/api/identidad/otp/*` se mantienen `[AllowAnonymous]` en este change (se protegen tras los changes de sus consumidores según §5.4).

## Risks / Trade-offs

- [JSON mal formado en `realm-ascenso.json` impide levantar Keycloak] → Mitigación: `RealmKeycloakTests` parsea y valida la estructura completa y los roles/mappers referenciados.
- [Secretos accidentales en `realm-ascenso.json` o `.env.example`] → Mitigación: `RealmKeycloakTests` falla si cualquier cliente tiene propiedad `secret`.
