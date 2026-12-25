## ADDED Requirements

### Requirement: Matriz canónica de roles, endpoints y menú del portal

El repositorio MUST mantener `docs/seguridad/matriz-roles.md` generado desde los controladores reales de los 8 microservicios, `deploy/keycloak/realm-ascenso.json` y `src/Web/src/shared/auth/navegacionPorRol.ts`, verificando `0` endpoints internos anónimos, `0` endpoints solo `[Authorize]` y documentando los escenarios base `401`/`403` por área.

#### Scenario: Inventario completo sin brechas de autorización

- **WHEN** se audita `docs/seguridad/matriz-roles.md` frente al código fuente de los 8 microservicios
- **THEN** cada endpoint HTTP aparece con su método, ruta, política/rol/permiso y requisito de 2FA, el conteo de endpoints internos anónimos es `0` y el de `solo [Authorize]` es `0`

#### Scenario: Coherencia con Keycloak y menú del portal

- **WHEN** se contrastan los roles de `deploy/keycloak/realm-ascenso.json`, `docs/seguridad/matriz-roles.md` y el menú del portal
- **THEN** solo figuran roles reales vigentes, no existe referencia activa al rol fantasma `"Auditor"` y cada entrada de menú coincide con sus roles autorizados
