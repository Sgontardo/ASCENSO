# CI y protección de ramas

Integración continua del repositorio y reglas mínimas para `develop` y `main`.
El workflow vive en `.github/workflows/ci.yml` y se ejecuta en cada
`pull_request` y `push` hacia esas ramas, además de poder lanzarse a mano con
`workflow_dispatch`.

## Qué valida

| Job | Nombre en GitHub | Qué hace |
|---|---|---|
| `backend` | `Backend (<servicio>)` | Restaura, compila en Release y ejecuta las pruebas de cada una de las 9 soluciones `.NET` (los 8 microservicios y el API Gateway; incluye las pruebas de integración con Testcontainers). Sube los reportes `.trx` como artefacto. |
| `frontend` | `Frontend (Web)` | En `src/Web`: `npm ci`, lint, verificación de tipos, pruebas y build. |
| `ci-gate` | **`CI Verde`** | Resume los dos jobs anteriores. Solo termina en verde si backend y frontend terminaron en verde. |

## Check obligatorio

El único check requerido por la protección de ramas es **`CI Verde`**.

No se deben marcar como obligatorios los jobs de la matriz (`Backend (...)`),
porque sus nombres cambian si se agrega o quita un servicio y la regla quedaría
bloqueada. `CI Verde` es un nombre estable que depende de todos los demás.

## Cómo activar la protección en GitHub

Requiere permisos de administrador del repositorio.

1. Ir a **Settings → Branches** (o **Rules → Rulesets**).
2. Crear o editar una regla para `develop` y otra para `main`.
3. Activar:
   - **Require a pull request before merging** (sin pushes directos).
   - **Require status checks to pass before merging** y seleccionar **`CI Verde`**
     como check obligatorio.
   - Opcional: exigir que la rama esté actualizada antes de mergear y requerir
     al menos una aprobación.
4. Guardar la regla.

El check `CI Verde` aparece en la lista de checks disponibles después de que el
workflow se haya ejecutado al menos una vez en el repositorio.

## Notas

- No se usan filtros `paths:`: un PR que solo toca documentación u OpenSpec
  también debe pasar por el workflow, porque el check es obligatorio.
- Las pruebas de integración necesitan Docker, que está disponible en los
  runners `ubuntu-latest`.
- Los reportes `.trx` se conservan 7 días como artefacto del workflow para
  diagnosticar fallos.
