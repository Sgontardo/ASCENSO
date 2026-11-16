# Spec técnico: Bitácora de auditoría y notificación (HU-26)

- **Reglas:** RN-03, RN-12, RD-09
- **Aplica a:** `ProgramaDeBecaRegistrado`, `ProgramaDeBecaModificado`, `CoordinadorDeProgramaAsignado`

---

## 1. Requisitos de bitácora

El sistema **MUST** registrar en la bitácora, por cada evento de esta HU:

| Campo | Descripción |
|---|---|
| `evento` | Nombre del evento (por ejemplo `ProgramaDeBecaRegistrado`) |
| `actorId` | Identificador del usuario que ejecutó la acción |
| `actorRol` | Rol con el que actuó |
| `fechaHora` | Fecha y hora con zona horaria, tomada de `IReloj` (UTC) |
| `agregadoId` | Identificador del programa |
| `justificacion` | Texto de justificación (obligatorio en modificaciones y cambio de Coordinador; en el registro se completa con una descripción estándar) |
| `datos` | Resumen de los datos relevantes (cobertura, cupo, presupuesto total, coordinador) |

Reglas:

1. **MUST** escribirse en la **misma transacción** que el cambio del agregado. Si la bitácora falla, el cambio no se confirma.
2. **MUST NOT** permitir edición ni borrado de entradas (solo inserción).
3. **MUST** incluir en `datos` el valor anterior y el nuevo en `ProgramaDeBecaModificado` y `CoordinadorDeProgramaAsignado`.
4. **MUST NOT** registrar datos sensibles del usuario que no sean necesarios para la auditoría.

## 2. Autorización

- **MUST** exigir rol Dirección y verificación en dos pasos (RN-12) antes de ejecutar el caso de uso.
- Un intento denegado **SHOULD** quedar registrado como evento de seguridad, sin crear datos de negocio.

## 3. Notificaciones

- **MUST** notificar al Coordinador responsable al registrar el programa y al ser asignado como nuevo responsable.
- El envío **MUST** hacerse fuera de la transacción de negocio.
- Si el envío falla, el sistema **MUST** reintentar en segundo plano con límite de reintentos y espera creciente, sin deshacer el registro.
- El contenido **MUST** indicar el nombre del programa y la acción esperada (completar la configuración, HU-27).

## 4. Datos y consistencia

- Índice único `(PeriodoInicioId, NombreNormalizado)`; la normalización quita espacios sobrantes y no distingue mayúsculas.
- `PresupuestoTotal` **MUST NOT** ser una columna editable; si se materializa, es de solo lectura y se recalcula desde los aportes.
- Los aportes **MUST** ser inmutables (RD-10).

## 5. Pruebas exigidas

- Una prueba de integración por cada evento verificando que la entrada de bitácora contiene todos los campos.
- Una prueba que simula la falla de la bitácora y verifica que no se persiste el programa.
- Una prueba que simula la falla del notificador y verifica que el programa queda registrado y se reintenta.
