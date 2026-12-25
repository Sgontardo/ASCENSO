## Context

A partir de `develop` (`a30dffb`, PR #268), los 11 endpoints internos anónimos y los 15 endpoints `solo [Authorize]` ya fueron cerrados en backend (PRs #248, #249, #250, #260 y #262), y las pantallas de las Áreas 4, 5, 6 y 7 ya están implementadas. Sin embargo, el portal aún arrastra `"Auditor"`, no existe `docs/seguridad/matriz-roles.md` consolidando el inventario real de seguridad, y `docker-compose.yml` omite `NEXT_PUBLIC_ADMINISTRACION_API_URL` y tres servicios en `web.depends_on`.

## Goals / Non-Goals

**Goals:**
- Eliminar por completo toda referencia activa al rol fantasma `"Auditor"` en `src/Web`.
- Generar `docs/seguridad/matriz-roles.md` directamente desde el código real (sin datos inventados ni aproximaciones).
- Completar el bloque `web` en `docker-compose.yml` y validar `docker compose config --quiet`.
- Archivar `area6-pantalla-politica-de-comunicacion` junto con este change.

**Non-Goals:**
- No modificar código C#, controladores `.NET`, migraciones EF Core ni `deploy/keycloak/realm-ascenso.json`.
- No crear seeds ni Excel maestro en este change (corresponden a los pasos siguientes de la misma rama).
- No ejecutar `git commit` ni `git push`.

## Decisions

### 1. Archivos exactos de `src/Web` a editar para retirar `"Auditor"`

1. `src/Web/src/shared/auth/tipos.ts`: quitar `| "Auditor"` de `RolAscenso`.
2. `src/Web/src/shared/auth/keycloakPkce.ts`: quitar `"Auditor"` de `ROLES_CONOCIDOS` (cualquier rol desconocido en `realm_access.roles` se descarta).
3. `src/Web/src/shared/auth/navegacionPorRol.ts`: en `clave: "comunicaciones"` cambiar `roles: ["Direccion", "Auditor"]` por `roles: ["Direccion"]`.
4. `src/Web/src/shared/auth/usuariosDePrueba.ts`: eliminar el objeto `id: "prueba-auditor"` (`Elena Auditora`).
5. `src/Web/src/shared/ui/ShellDelPortal.tsx`: quitar `Auditor: "Auditor"` de `ETIQUETAS_ROL`.
6. `src/Web/src/features/identidad/tipos.ts`: quitar `"Auditor"` de `ROLES_DEL_PERSONAL`.
7. `src/Web/src/shared/auth/__tests__/usuariosDePrueba.test.ts`, `navegacionPorRol.test.ts` y `keycloakPkce.test.ts`: validar exactamente los 6 roles reales, ausencia de `"Auditor"`/`prueba-auditor` y descarte de roles desconocidos en PKCE.

### 2. Estructura obligatoria de `docs/seguridad/matriz-roles.md`

1. **Catálogo oficial de roles (`deploy/keycloak/realm-ascenso.json`):** separar los 6 roles humanos del portal (`Postulante`, `Becario`, `Coordinador`, `MiembroDelComite`, `Direccion`, `AdministradorFinanciero`), roles técnicos/compatibilidad (`PersonalInterno`, `BecarioA`) y roles M2M/externos (`Integracion`, `ServicioInterno`, `Universidad`). Incluir nota explicando el retiro de `"Auditor"` (auditoría y exportación corresponden a `Direccion` y `AdministradorFinanciero`).
2. **Resumen cuantitativo por microservicio:** total de endpoints, endpoints con rol/política/permiso explícito, públicos por diseño (justificados), endpoints internos anónimos (`0`) y endpoints `solo [Authorize]` (`0`).
3. **Inventario completo de endpoints de los 8 microservicios:** extraído programáticamente leyendo todos los `*Controller.cs` bajo `src/*/Ascenso.*.Api/Controllers/` y sus atributos `[Route]`, `[Http*]`, `[Authorize(...)]`, `[AllowAnonymous]`, `[RequierePermiso]` y `[RequiereTipoDeUsuario]`. Una tabla por microservicio con columnas: `Controlador.Acción | Método | Ruta | Política / Roles / Permiso | 2FA | Tipo`.
4. **Matriz del menú del portal (`src/Web/src/shared/auth/navegacionPorRol.ts`):** `Clave | Etiqueta | Ruta | Área | Roles | Jefatura | Guardia 2FA`.
5. **Escenarios base `401`/`403` por área:** resumen listo para la defensa y el futuro Excel maestro de certificación.

### 3. Ajuste exacto en `docker-compose.yml` (bloque `web`)

- En `web.build.args`, añadir:
  `NEXT_PUBLIC_ADMINISTRACION_API_URL: ${NEXT_PUBLIC_ADMINISTRACION_API_URL:-http://localhost:${ADMINISTRACION_PORT:-5007}}`
- En `web.depends_on`, añadir:
  - `comunicaciones: { condition: service_started }`
  - `reporteria: { condition: service_started }`
  - `administracion: { condition: service_started }`

### 4. Sincronización y archivado de `area6-pantalla-politica-de-comunicacion`

- Sincronizar `### Requirement: Configuración de recordatorios y avisos en el portal` al final de `openspec/specs/web-frontend/spec.md` (sin encabezados `## ADDED Requirements` y conservando `## Purpose`).
- Mover `openspec/changes/area6-pantalla-politica-de-comunicacion/` a `openspec/changes/archive/2026-12-25-area6-pantalla-politica-de-comunicacion/`.

### 5. Seguridad

- No incluir secretos, tokens ni credenciales reales en `docs/seguridad/matriz-roles.md` ni en `docker-compose.yml`.

## Risks / Trade-offs

- **Pruebas que asumían 7 roles:** `usuariosDePrueba.test.ts` actualmente valida `7 roles` e incluye `Auditor`. Mitigación: actualizar primero las pruebas (TDD rojo → verde) antes de editar `usuariosDePrueba.ts` y `tipos.ts`.
- **Conteo de endpoints:** Atributos en nivel de clase y de método se combinan. Mitigación: al extraer el inventario de `*Controller.cs`, heredar `[Route]`, `[Authorize]` y `[AllowAnonymous]` de la clase cuando el método no los sobrescribe explícitamente.
