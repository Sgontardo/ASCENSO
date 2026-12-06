# Design: HU-60 Evaluar la solicitud de pausa

## Context

Ver `proposal.md` y `specs/seguimiento/spec.md`. Reutiliza `Beca.Suspender` (HU-55) con el tipo `PausaSolicitada`.

## Goals / Non-Goals

**Goals:** `AprobarPausa`, `RechazarPausa`, `AplicarPausa`, proceso diario de inicio de pausas y bandeja.
**Non-Goals:** reactivar la beca al terminar la pausa y ampliar o alertar la revisión (implementadas en los changes `hu46` y `hu47` del Área 4 por acuerdo A1/A2); la detención de pagos (Área 4). CA-60.5 queda como dependencia: se probará cuando exista la reactivación (`hu47`).

## Decisions

### 1. Aprobar y rechazar
`Beca.AprobarPausa(solicitudId, contexto)` cambia la solicitud a `Aprobada` y publica `PausaAprobada`; si el inicio es hoy, llama a `AplicarPausa` en la misma unidad de trabajo. `RechazarPausa(solicitudId, motivo, contexto)` exige motivo y publica `PausaRechazada`.

### 2. `AplicarPausa(solicitudId, hoy)`
En la fecha de inicio ejecuta `Suspender(Tipo=PausaSolicitada, Motivo=motivo de la solicitud, AccionEsperada="presentar constancia de reincorporación y matrícula al terminar la pausa", FechaDeRevision=fin)`. Si la beca ya no es `Activa`/`Renovada` (suspendida por otra causa, revocada o concluida), no se aplica y se informa al Coordinador (FA-3). Idempotente: aplica una sola vez.

### 3. Proceso diario
Hangfire; busca solicitudes `Aprobada` con inicio ≤ hoy aún sin aplicar (`IReloj`). Registra `(solicitud, día)` para no repetir al reanudarse.

### 4. API
| Método y ruta (`/api/seguimiento`) | Caso de uso | Autorización |
|---|---|---|
| `GET /pausas` | bandeja del Coordinador | `Coordinador` + 2FA |
| `POST /pausas/{id}/aprobar` | `AprobarPausa` | `Coordinador` + 2FA |
| `POST /pausas/{id}/rechazar` `{ motivo }` | `RechazarPausa` | `Coordinador` + 2FA |

Alcance por programa y sin conflicto de interés. La bandeja (`GET /pausas`) consulta `IConsultaDeDesembolsosPendientes` (puerto de lectura hacia Área 4 definido en HU-58) para mostrar los desembolsos programados que quedarían detenidos; si Área 4 no responde, devuelve la bandeja indicando que el detalle financiero no está disponible temporalmente.

### 5. Eventos
`PausaAprobada` / `PausaRechazada`: `solicitudId`, `becaId`, `becarioId`, `personaId`, `programaId`, `inicio`, `fin`, `motivo`, `instante`. La suspensión publica `BecaSuspendida` con `becaId`, `suspensionId`, `becarioId`, `personaId`, `programaId`, `tipo = PausaSolicitada`, `motivo`, `accionEsperada`, `fechaDeRevision = fin`, `revisionIndefinida = false`, `versionDeEstado` e `instante` (el Área 4 detiene pagos, registra la revisión y notifica al Administrador financiero).

## Risks / Trade-offs

- [Una pausa aprobada con inicio futuro puede chocar con otra suspensión] → FA-3: no se aplica y se avisa.
- [Sin HU-47, el cierre de la pausa depende de otro change] → documentado en Non-Goals.

## Migration Plan

Migración con el campo "aplicada" de `solicitudes_de_pausa`. Rollback: revertirla.

## Open Questions

- Si la aprobación con inicio hoy debe reportar éxito aunque la suspensión falle (se asume que no: falla toda la operación).
