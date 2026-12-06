# Design: HU-57 Evaluar la solicitud de renovación

## Context

Ver `proposal.md` y `specs/seguimiento/spec.md`. Cruza `Beca` (`Renovacion`) y `SeguimientoAcademico` (evaluación vigente): la decisión se basa en un dictamen calculado en `Application` y entregado al agregado como VO (`06`, `09`).

## Goals / Non-Goals

**Goals:** `PoliticaDeRenovacion`, `Beca.AprobarRenovacion`, `Beca.RechazarRenovacion`, reintento de reserva y bandeja.
**Non-Goals:** concluir la beca (HU-58); la reserva en sí (Área 3).

## Decisions

### 1. Dictamen
`PoliticaDeRenovacion.Dictaminar(evaluacionVigente, promedio, minimoDeRenovacion, reserva, hayConsecuenciaPendiente)` → `DictamenDeRenovacion` (aprobable sí/no, motivo, promedio frente al mínimo, reserva efectiva). El mínimo sale de `IConfiguracionDelPrograma`.

### 2. `Beca.AprobarRenovacion(dictamen, contexto)`
Solo con dictamen aprobable (INV-BEC-08). Cambia la renovación a `Aprobada`, la beca a `Renovada`, suma un periodo cubierto y fija el nuevo monto aprobado. Publica `RenovacionAprobada` y `BecaRenovada`.

### 3. `Beca.RechazarRenovacion(motivo, contexto)`
Exige motivo (INV-BEC-09); la renovación queda `Rechazada`, publica `RenovacionRechazada`. **La beca no cambia de estado**: HU-57 dice "concluir la beca" en su requisito, pero INV-BEC-09 y CA-57.2 la dejan encaminada a Concluida al terminar el periodo; este diseño sigue los CA. La conclusión la ejecuta HU-58 al terminar el periodo o, si ya terminó, en su siguiente ejecución.

### 4. Reserva pendiente
Si la reserva es `SinReserva`, el handler vuelve a publicar `RenovacionSolicitada` y responde "reserva en curso"; si aún está en `ReservaSolicitada`, responde "reserva en curso" sin duplicar la solicitud; si está en `MontoPendienteDeCalcular`, impide aprobar hasta contar con el monto y la reserva efectiva. El Coordinador aprueba cuando llega `PresupuestoReservado` (HU-57 FA-2). Si no hay presupuesto, rechaza con el motivo "sin presupuesto disponible en el programa" sin afectar el registro académico. El disponible del programa mostrado en bandeja (CA-57.4) se proyecta desde `PresupuestoReservado`/`ReservaDePresupuestoRechazada`.

### 5. Solicitud sin evaluación
Con el reporte aún no evaluado, la solicitud aparece "en espera del reporte académico" y no admite decisión. `PeriodoActualCambiado` (Área 7) no modifica la solicitud ni la beca (RN-24).

### 6. API
| Método y ruta (`/api/seguimiento`) | Caso de uso | Autorización |
|---|---|---|
| `GET /renovaciones` | bandeja del Coordinador | `Coordinador` + 2FA |
| `POST /renovaciones/{id}/aprobar` | `AprobarRenovacion` | `Coordinador` + 2FA |
| `POST /renovaciones/{id}/rechazar` `{ motivo }` | `RechazarRenovacion` | `Coordinador` + 2FA |

Alcance por programa asignado y sin conflicto de interés (`IConflictoDeInteresPort`).

### 7. Eventos
- `RenovacionAprobada`: `renovacionId`, `becaId`, `becarioId`, `personaId`, `programaId`, `periodo` (código del nuevo periodo), `periodoAcademicoId`, `instante`.
- `BecaRenovada`: `becaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `compromisoExigido`, `versionDeEstado`, `instante` (lo consume el Área 4).
- `RenovacionRechazada`: `renovacionId`, `becaId`, `becarioId`, `personaId`, `programaId`, `motivo`, `instante` (el Área 3 libera la reserva).

## Risks / Trade-offs

- [Aprobar mientras se suspende o revoca] → la beca bloqueada; la segunda operación falla por INV-BEC-01.
- [El rechazo no concluye de inmediato] → la beca sigue recibiendo desembolsos del periodo en curso, como prevén los CA.

## Migration Plan

Sin tablas nuevas; migración con los campos de dictamen y decisión de `renovaciones`. Rollback: revertirla.

## Open Questions

- Si "sin consecuencia pendiente" incluye propuestas de llamado de atención ya aplicadas (se asume que no).
- Acordar con el Área 3 (D6) si agregará un consumidor de `RenovacionRechazada` o si Área 5 invocará `POST /api/programas/{id}/reservas/{origenId}/liberacion`.
