# Design: HU-60 Evaluar la solicitud de pausa

## Context

Ver `proposal.md` y `specs/seguimiento/spec.md`. Reutiliza `Beca.Suspender` (HU-55) con el tipo `PausaSolicitada`.

## Goals / Non-Goals

**Goals:** `AprobarPausa`, `RechazarPausa`, `AplicarPausa`, proceso diario de inicio de pausas y bandeja.
**Non-Goals:** la prórroga y la reactivación se implementan como comandos de HU-46 y HU-47 en Gestión de la Beca. Desembolsos es responsable de detener los pagos. CA-60.5 se verifica con HU-47. La alerta y el escalamiento se acuerdan en D11.

## Decisions

Gestión de la Beca suspende al aplicar la pausa, cambia la fecha de revisión en HU-46 y reactiva en HU-47. Desembolsos aplica los efectos financieros. D11 cubre la alerta y D14 la lectura de programados con degradación.

### 1. Aprobar y rechazar
`Beca.AprobarPausa(solicitudId, contexto)` cambia la solicitud a `Aprobada` y publica `PausaAprobada`; si el inicio es hoy, llama a `AplicarPausa` en la misma unidad de trabajo. `RechazarPausa(solicitudId, motivo, contexto)` exige motivo y publica `PausaRechazada`.

### 2. `AplicarPausa(solicitudId, hoy)`
En la fecha de inicio ejecuta `Suspender(Tipo=PausaSolicitada, Motivo=motivo de la solicitud, AccionEsperada="presentar constancia de reincorporación y matrícula al terminar la pausa", FechaDeRevision=fin)`. Si la beca ya no es `Activa`/`Renovada` (suspendida por otra causa, revocada o concluida), no se aplica y se informa al Coordinador (FA-3). Idempotente: aplica una sola vez.

### 3. Proceso diario
Hangfire; busca solicitudes `Aprobada` con inicio ≤ hoy aún sin aplicar (`IReloj`). Registra `(solicitud, día)` para no repetir al reanudarse.

### 4. API
| Método y ruta (prefijo objetivo `/api/becas`, sujeto a D13) | Caso de uso | Autorización |
|---|---|---|
| `GET /pausas` | bandeja del Coordinador | `Coordinador` + 2FA |
| `POST /pausas/{id}/aprobar` | `AprobarPausa` | `Coordinador` + 2FA |
| `POST /pausas/{id}/rechazar` `{ motivo }` | `RechazarPausa` | `Coordinador` + 2FA |

Alcance por programa y sin conflicto de interés. La bandeja (`GET /pausas`) consulta `IConsultaDeDesembolsosPendientes` (puerto de lectura hacia Área 4 definido en HU-58) para mostrar los desembolsos programados que quedarían detenidos; si Área 4 no responde, devuelve la bandeja indicando que el detalle financiero no está disponible temporalmente.

### 5. Eventos
`PausaAprobada` / `PausaRechazada`: `solicitudId`, `becaId`, `becarioId`, `personaId`, `programaId`, `inicio`, `fin`, `motivo`, `instante`. La suspensión publica `BecaSuspendida` con `becaId`, `suspensionId`, `becarioId`, `personaId`, `programaId`, `tipo = PausaSolicitada`, `motivo`, `accionEsperada`, `fechaDeRevision = fin`, `revisionIndefinida = false`, `versionDeEstado` e `instante` (el Área 4 detiene pagos, recibe la fecha de revisión. El aviso al Administrador financiero se entrega por Comunicaciones).

## Risks / Trade-offs

- [Una pausa aprobada con inicio futuro puede chocar con otra suspensión] → FA-3: no se aplica y se avisa.
- [Sin HU-47, el cierre de la pausa depende de otro change] → documentado en Non-Goals.

## Migration Plan

Migración con el campo "aplicada" de `solicitudes_de_pausa`. Rollback: revertirla.

## Open Questions

- Si la aprobación con inicio hoy debe reportar éxito aunque la suspensión falle (se asume que no: falla toda la operación).
