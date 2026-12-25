## 1. Pruebas primero (TDD — fase roja)

- [x] 1.1 Actualizar `src/Web/src/shared/auth/__tests__/usuariosDePrueba.test.ts` siguiendo patrón AAA (Arrange, Act, Assert) y nombres de 3 segmentos (`Unidad_Escenario_ResultadoEsperado`), exigiendo exactamente los 6 roles humanos oficiales y la ausencia de `"Auditor"` y `prueba-auditor`.
- [x] 1.2 Ampliar `src/Web/src/shared/auth/__tests__/navegacionPorRol.test.ts` y `src/Web/src/shared/auth/__tests__/keycloakPkce.test.ts` (AAA, 3 segmentos) verificando que ninguna entrada de `NAVEGACION` incluye `"Auditor"`, que `comunicaciones` solo permite `Direccion` y que `keycloakPkce` descarta `"Auditor"` en `realm_access.roles`.
- [x] 1.3 Ejecutar `npm test` en `src/Web` y confirmar la fase roja esperada antes de editar código fuente.

## 2. Eliminación del rol fantasma Auditor y ajuste de Compose

- [x] 2.1 Retirar `"Auditor"` de `src/Web/src/shared/auth/tipos.ts`, `keycloakPkce.ts`, `navegacionPorRol.ts`, `usuariosDePrueba.ts`, `src/Web/src/shared/ui/ShellDelPortal.tsx` y `src/Web/src/features/identidad/tipos.ts`.
- [x] 2.2 Actualizar el servicio `web` en `docker-compose.yml` agregando `NEXT_PUBLIC_ADMINISTRACION_API_URL: ${NEXT_PUBLIC_ADMINISTRACION_API_URL:-http://localhost:${ADMINISTRACION_PORT:-5007}}` en `build.args` y `comunicaciones`, `reporteria` y `administracion` en `depends_on`.

## 3. Generación de la matriz de seguridad desde el código real

- [x] 3.1 Generar `docs/seguridad/matriz-roles.md` inspeccionando programáticamente `deploy/keycloak/realm-ascenso.json`, todos los `*Controller.cs` de `src/*/Ascenso.*.Api/Controllers/` y `src/Web/src/shared/auth/navegacionPorRol.ts`, incluyendo las 5 secciones de `design.md` y confirmando `0` endpoints internos anónimos, `0` endpoints solo `[Authorize]` y `0` referencias activas a `"Auditor"`.

## 4. Verificación y cierre OpenSpec

- [x] 4.1 Ejecutar `npm test`, `npm run lint` y `npm run build` en `src/Web` (0 errores) y `docker compose config --quiet` (OK). Confirmar cero cambios en código C# y cero secretos añadidos.
- [x] 4.2 Sincronizar el delta spec de `area6-pantalla-politica-de-comunicacion` en `openspec/specs/web-frontend/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`) y moverlo a `openspec/changes/archive/2026-12-25-area6-pantalla-politica-de-comunicacion/`.
- [x] 4.3 Validar `openspec validate seguridad-matriz-roles-y-limpieza-auditor --strict`, sincronizar sus deltas en `openspec/specs/control-de-acceso/spec.md` y `openspec/specs/web-frontend/spec.md`, marcar checkboxes `[x]`, mover el change a `openspec/changes/archive/2026-12-25-seguridad-matriz-roles-y-limpieza-auditor/` y ejecutar `openspec validate --specs` (0 failed).
