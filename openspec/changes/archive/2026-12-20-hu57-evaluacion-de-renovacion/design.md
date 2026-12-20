# Design: HU-57 Evaluar la solicitud de renovación

## Context

Ver `proposal.md` y `specs/seguimiento/spec.md`. Cruza `Beca` (`Renovacion`) y `SeguimientoAcademico` (evaluación vigente): la decisión se basa en un dictamen calculado en `Application` y entregado al agregado como VO (`06`, `09`).

## Goals / Non-Goals

**Goals:** `PoliticaDeRenovacion`, `Beca.AprobarRenovacion`, `Beca.RechazarRenovacion`, reintento de reserva y bandeja.
**Non-Goals:** concluir la beca (HU-58); la reserva en sí (Área 3).

## Decisions

La evaluación usa la reserva efectiva obtenida en HU-56 o reintenta por HTTP según D6. Revalidar la beca tras la llamada remota. La liberación al rechazar debe recuperarse si falla.

### 1. Dictamen
`PoliticaDeRenovacion.Dictaminar(evaluacionVigente, promedio, minimoDeRenovacion, reserva, hayConsecuenciaPendiente)` → `DictamenDeRenovacion` (aprobable sí/no, motivo, promedio frente al mínimo, reserva efectiva). El mínimo sale de `IConfiguracionDelPrograma`.

### 2. `Beca.AprobarRenovacion(dictamen, contexto)`
Solo con dictamen aprobable (INV-BEC-08). Cambia la renovación a `Aprobada`, la beca a `Renovada`, suma un periodo cubierto y fija el nuevo monto aprobado. Publica `RenovacionAprobada` y `BecaRenovada`.

### 3. `Beca.RechazarRenovacion(motivo, contexto)`
Exige motivo (INV-BEC-09); la renovación queda `Rechazada`, publica `RenovacionRechazada`. **La beca no cambia de estado**: INV-BEC-09 y CA-57.2 dejan la beca encaminada a Concluida al terminar el periodo. La conclusión la ejecuta HU-58 al terminar el periodo o, si ya terminó, en su siguiente ejecución.

### 4. Reserva pendiente

Reutilizar una reserva confirmada para la misma renovación. Si existe monto y falta reserva, gestionar el reintento por HTTP según D6. Mientras el resultado sea desconocido, informar «reserva en curso» y reconciliar la misma operación. Si hay rechazo confirmado, mostrar el disponible de Programas. Revalidar el estado y el dictamen antes de confirmar la aprobación. Si falla la operación local tras adquirir una reserva que ya no corresponde, coordinar la compensación recuperable con Programas.

### 5. Solicitud sin evaluación
Con el reporte aún no evaluado, la solicitud aparece "en espera del reporte académico" y no admite decisión. `PeriodoActualCambiado` (Área 7) no modifica la solicitud ni la beca (RN-24).

### 6. API
| Método y ruta (prefijo objetivo `/api/becas`, sujeto a D13) | Caso de uso | Autorización |
|---|---|---|
| `GET /renovaciones` | bandeja del Coordinador | `Coordinador` + 2FA |
| `POST /renovaciones/{id}/aprobar` | `AprobarRenovacion` | `Coordinador` + 2FA |
| `POST /renovaciones/{id}/rechazar` `{ motivo }` | `RechazarRenovacion` | `Coordinador` + 2FA |

Alcance por programa asignado y sin conflicto de interés (`IConflictoDeInteresPort`).

La aprobación en la API de transición usa `POST /api/seguimiento/becas/{becaId}/renovaciones/{renovacionId}/aprobar`. Exige rol `Coordinador`, segundo factor y coincidencia con el coordinador autorizado del contexto vigente. Gestión calcula la permanencia combinando las condiciones del contexto con el reporte certificado que entregó la cuenta autorizada de la universidad. El solicitante y el coordinador no pueden suministrar el dictamen desde las rutas públicas. Una aprobación sin reporte vigente, con conflicto de interés o sin reserva confirmada se rechaza.

### 7. Eventos
- `RenovacionAprobada`: `renovacionId`, `becaId`, `becarioId`, `personaId`, `programaId`, `periodo` (código del nuevo periodo), `periodoAcademicoId`, `instante`.
- `BecaRenovada`: `becaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `compromisoExigido`, `versionDeEstado`, `instante` (lo consume el Área 4).
- `RenovacionRechazada`: `renovacionId`, `becaId`, `becarioId`, `personaId`, `programaId`, `motivo`, `instante` (la liberación queda registrada como obligación recuperable según D6).

## Risks / Trade-offs

- [Aprobar mientras se suspende o revoca] → la beca bloqueada; la segunda operación falla por INV-BEC-01.
- [El rechazo no concluye de inmediato] → la beca sigue recibiendo desembolsos del periodo en curso, como prevén los CA.

## Migration Plan

Sin tablas nuevas; migración con los campos de dictamen y decisión de `renovaciones`. Rollback: revertirla.

## Open Questions

- Si "sin consecuencia pendiente" incluye propuestas de llamado de atención ya aplicadas (se asume que no).
- Cerrar con Programas la liberación tras rechazo y las claves de reintento según D6.
