# 05 · Agregados: resumen

| Agregado | BC | Raíz | Entidades internas | Clave / unicidad | Invariantes | HU |
|---|---|---|---|---|---|---|
| Usuario | Identidad y Acceso | `Usuario` | — | `UsuarioId` (= id del proveedor); único por `Correo` | I-U1 a I-U7 | HU-73, HU-74, HU-75 |
| Tipo de usuario | Identidad y Acceso | `TipoDeUsuario` | — | `Nombre` único | I-T1 a I-T5 | HU-76 |
| Catálogo de incompatibilidades | Identidad y Acceso | `CatalogoDeIncompatibilidades` | `ReglaDeIncompatibilidad` | Una sola instancia | Par sin repetir ni reflexivo | HU-76 (RD-24) |
| Conflicto de interés | Identidad y Acceso | `ConflictoDeInteres` | — | Único por `(declarante, postulante)` | I-CI1 a I-CI4 | HU-79 (y HU-17) |
| Responsable alterno | Identidad y Acceso | `ResponsableAlterno` | — | `(postulante, programa)` | Alterno sin conflicto; Dirección → otra Dirección | HU-79 |
| Calendario académico | Calendario Académico | `CalendarioAcademico` | `PeriodoAcademico` | Una sola instancia (`CalendarioId` fijo) | I-CA1 a I-CA5 | HU-78 |

Además:

- **Servicio de dominio** `ServicioDeAutorizacion` (HU-77): punto único de decisión de acceso, usado por todas las áreas ([09](09-servicio-de-autorizacion.md)).
- **Modelo de lectura** `ProyeccionDeIndicadores` (HU-80): no es un agregado ([11](11-modelo-de-lectura-panel-de-indicadores.md)).

## Por qué estos límites

**`Usuario` no guarda contraseñas ni secretos.** La autenticación es genérica y la hace el proveedor de identidad (Keycloak) detrás de una capa anticorrupción. `Usuario` guarda lo que es del negocio: clase, roles fijos, tipo, alcance, estado.

**`TipoDeUsuario` es un agregado separado de `Usuario`.** Un cambio de permisos del tipo aplica a todos sus usuarios desde la siguiente operación (I-T4); si los permisos vivieran en cada usuario, habría que tocar a todos en una transacción.

**`CatalogoDeIncompatibilidades` es su propio agregado.** Lo cambia la Dirección (acción registrada en la bitácora) y lo consultan todas las validaciones de `TipoDeUsuario`.

**`ConflictoDeInteres` es entre personas y vive aquí, no en Evaluación.** La autorización necesita verlo para bloquear el acceso, y la regla es la misma para el evaluador (HU-17) y para el Coordinador/Dirección (HU-79) (D-A7-03).

**`CalendarioAcademico` es la raíz y no `PeriodoAcademico`.** Las reglas cruzan periodos (no solaparse, un solo Actual); un periodo aislado no puede garantizarlas.

## Referencias entre agregados

Solo por identidad: `Usuario` guarda `TipoDeUsuarioId` y `PersonaId`; `ConflictoDeInteres` guarda `UsuarioId` (declarante) y `PersonaId` (postulante); `ResponsableAlterno` guarda `ConflictoId`, `ProgramaId` y `UsuarioId`. Nunca por objeto.

## Alternativas descartadas

| Alternativa | Motivo del descarte |
|---|---|
| Implementar contraseñas, 2FA y bloqueo en el propio modelo | Es genérico; Keycloak ya lo resuelve (subdominio genérico) |
| Permisos dentro del token JWT como única fuente | Los cambios tardarían hasta que expire el token (D-A7-06) |
| Un registro de conflictos por área | Dos mecanismos para la misma regla; la autorización no vería los de otra área (D-A7-03) |
| `PeriodoAcademico` como raíz | No puede proteger "uno solo Actual" ni "sin solapamiento" |
| El panel de indicadores como contexto propio | Es un modelo de lectura igual al consolidado institucional (D-A7-02) |
