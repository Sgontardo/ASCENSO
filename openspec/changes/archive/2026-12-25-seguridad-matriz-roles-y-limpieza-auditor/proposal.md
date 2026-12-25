## Why

El portal `src/Web` todavía conserva referencias al rol fantasma `"Auditor"` (ausente en `deploy/keycloak/realm-ascenso.json`), falta la matriz canónica `Roles × Endpoints × Menú` solicitada por el profesor, el bloque `web` en `docker-compose.yml` omite la variable `NEXT_PUBLIC_ADMINISTRACION_API_URL` y tres dependencias de arranque, y el change ya implementado `area6-pantalla-politica-de-comunicacion` (PR #258) sigue sin archivar.

**Trazabilidad:**
- **RF / Reglas:** RF-37 (control de acceso granular por rol y permiso), RN-12 (verificación en dos pasos para personal), punto crítico #1 del profesor (matriz `Roles × Endpoints × Menú` y alineación del portal con Keycloak), despliegue contenedorizado de `src/Web` e higiene OpenSpec.
- **Microservicio(s) afectado(s):** `src/Web` (limpieza de `"Auditor"`), `docker-compose.yml` (bloque `web`), documentación `docs/seguridad/matriz-roles.md` (auditoría de solo lectura sobre los 8 servicios `.NET`, `deploy/keycloak/realm-ascenso.json` y `src/Web`) y archivado de `area6-pantalla-politica-de-comunicacion`. Sin cambios en código C# ni migraciones EF Core.

## What Changes

- Eliminación del rol fantasma `"Auditor"` en los 7 archivos de `src/Web` donde aún figura (`shared/auth/tipos.ts`, `keycloakPkce.ts`, `navegacionPorRol.ts`, `usuariosDePrueba.ts`, `shared/ui/ShellDelPortal.tsx`, `features/identidad/tipos.ts` y `shared/auth/__tests__/usuariosDePrueba.test.ts`), dejando únicamente los 6 roles humanos oficiales de Keycloak (`Postulante`, `Becario`, `Coordinador`, `MiembroDelComite`, `Direccion`, `AdministradorFinanciero`).
- Generación verificable de `docs/seguridad/matriz-roles.md` desde el código fuente real: catálogo de roles del realm, resumen cuantitativo por servicio, inventario completo de endpoints de los 8 microservicios, tabla completa del menú del portal y escenarios base `401`/`403` por área.
- Ajuste del servicio `web` en `docker-compose.yml`: añadir `NEXT_PUBLIC_ADMINISTRACION_API_URL` en `build.args` y `comunicaciones`, `reporteria` y `administracion` en `depends_on`.
- Sincronización del delta spec y archivado de `openspec/changes/area6-pantalla-politica-de-comunicacion` (14/14 tareas completadas en PR #258).

## Capabilities

### New Capabilities

*(Ninguna)*

### Modified Capabilities

- `control-de-acceso`: Exige mantener la matriz canónica `docs/seguridad/matriz-roles.md` generada desde el código real con 0 endpoints internos anónimos y 0 endpoints `solo [Authorize]`.
- `web-frontend`: Alinea `RolAscenso`, navegación, usuarios demo y PKCE con los 6 roles humanos reales de Keycloak (sin `"Auditor"`) y completa las dependencias del contenedor `web` en `docker-compose.yml`.

## Impact

- Ediciones puntuales en 6 archivos fuente y pruebas de `src/Web`, además de `docker-compose.yml`.
- Nuevo documento `docs/seguridad/matriz-roles.md`.
- Sincronización de specs y archivado de `area6-pantalla-politica-de-comunicacion` y de este mismo change.
- Sin cambios en backend `.NET`, migraciones EF Core ni secretos.
