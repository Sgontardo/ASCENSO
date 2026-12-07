# Design: HU-54 Evaluar el cumplimiento de las condiciones de permanencia

## Context

Ver `proposal.md` y `specs/seguimiento/spec.md`. Usa `SeguimientoAcademico` (HU-51/52) y la entidad `ConsecuenciaPropuesta` (HU-53).

## Goals / Non-Goals

**Goals:** `EvaluadorDePermanencia` puro, `SeguimientoAcademico.Evaluar`, llamado automático, propuestas de suspensión o revocación, historial de evaluaciones y consulta para el becario.
**Non-Goals:** confirmar, ajustar o descartar la consecuencia (HU-55); suspender o revocar la beca.

## Decisions

Gestión de la Beca aplica las condiciones de permanencia. Programas proporciona la configuración mediante un contrato interno con identidad de servicio (D5).

### 1. Servicio de dominio
`EvaluadorDePermanencia.Evaluar(reporteVigente, condiciones)` devuelve `EvaluacionPermanencia` con `ResultadoDeCondicion[]` (esperado, obtenido, cumple) y la consecuencia más severa (`Consecuencia.MasSevera`). Es puro y no usa infraestructura. Una evaluación `Cumple` solo si todas las condiciones se cumplen (INV-SEG-05).

### 2. Disparo
Manejador síncrono de `ReporteAcademicoRecibido` y de `ReporteAcademicoCertificadoPorUniversidad` (cuando el reporte queda completo). Las condiciones salen de `IConfiguracionDelPrograma`. Usa `ResolutorDeReporteVigente`; con discrepancia usa el de la universidad y avisa al Coordinador.

### 3. Resultado
- `Cumple`: reporte `Evaluado`, `PermanenciaCumplida`, aviso al becario.
- `NoCumple`: `PermanenciaIncumplida`. Si la consecuencia es `LlamadoDeAtencion`, se registra `LlamadoDeAtencionRegistrado` y se notifica al becario la condición y el objetivo del próximo periodo. Si es suspensión o revocación, se crea `ConsecuenciaPropuesta` `Pendiente` y la beca no cambia (INV-SEG-06).

### 4. Reevaluación
Si el reporte vigente es reemplazado antes de aplicar la consecuencia (por llegada posterior del reporte certificado de la universidad en HU-52 o por corrección autorizada por el Coordinador, ya que el Becario no puede reemplazar un reporte `Evaluado` según INV-SEG-04), se repite la evaluación y la anterior se conserva en el historial; la propuesta pendiente se cierra como `NoAplicable` (INV-SEG-07).

### 5. API
| Método y ruta (prefijo objetivo `/api/becas`, sujeto a D13) | Caso de uso | Autorización |
|---|---|---|
| `GET /mi-beca/permanencia/{periodo}` | consulta de la evaluación con esperado, obtenido y siguiente paso | `Becario` |

### 6. Eventos
`PermanenciaCumplida`, `PermanenciaIncumplida`, `LlamadoDeAtencionRegistrado`: `becaId`, `becarioId`, `personaId`, `programaId`, `periodoAcademicoId`, `periodo`, `condicionesIncumplidas` (nombre, esperado, obtenido), `consecuencia`, `instante`.

## Risks / Trade-offs

- [Los tipos de condición pueden crecer] → `ValorDeCondicion` y `CondicionDePermanencia` cierran el contrato; un tipo nuevo exige actualizar el evaluador y sus pruebas.
- [Evaluar con un reporte incompleto] → solo se evalúa un reporte completo (INV-SEG-01).

## Migration Plan

Migración con `evaluaciones_permanencia` y los campos de la propuesta. Rollback: revertirla.

## Open Questions

- Estructura de las condiciones y acceso autenticado de servicio al contrato de configuración de Programas (D5).
- Qué consecuencia se asume si una condición no tiene ninguna configurada.
