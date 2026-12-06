# Design: HU-45 Suspender una beca y detener sus desembolsos

## Context

Ver `proposal.md` y `specs/desembolsos/spec.md`. Abarca dos microservicios desacoplados (acuerdo A1/A2):
- `Ascenso.Seguimiento`: expone el comando directo del Coordinador `SuspenderBeca` sobre el agregado `Beca` (reutilizando `Beca.Suspender` de `hu55`) y publica `BecaSuspendida` por outbox.
- `Ascenso.Desembolsos`: esta es la primera HU del servicio financiero que **reacciona a un evento de otro microservicio**; las HU-47 y HU-48 reutilizan su patrón. Modelo: `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` (INV-CAL-10) y `10-eventos-de-dominio.md`.

Restricción: no hay transacciones compartidas entre microservicios. `Ascenso.Seguimiento` es el único dueño del estado de la beca; `Ascenso.Desembolsos` reacciona de forma asíncrona e idempotente.

## Goals / Non-Goals

**Goals:**
- Endpoint y handler `SuspenderBeca` en `Ascenso.Seguimiento` (reutilizando `Beca.Suspender`, `IConflictoDeInteresPort` y `ContextoDeDecision`).
- `DetenerProgramados` en el agregado.
- Manejador de `BecaSuspendida` idempotente y tolerante a desorden.
- Contrato de los eventos de estado de la beca que consume este servicio.

**Non-Goals:**
- La alerta diaria de revisión (HU-46).
- Liberar presupuesto (la suspensión no lo hace).

## Decisions

### 1. `DetenerProgramados` en `CalendarioDeDesembolsos`
`Result DetenerProgramados(DateTimeOffset ahora)`: cada desembolso Programado pasa a Detenido; los demás no cambian; registra `DesembolsoDetenido` por cada uno. Sin Programados, devuelve éxito sin eventos.

### 2. Contrato de los eventos de estado (de Seguimiento)
Todos incluyen `becaId`, `versionDeEstado` (entero creciente por beca) e `instante` (payload alineado con `docs/ddd/area-4/10-eventos-de-dominio.md` y `docs/ddd/area-5/10-eventos-de-dominio.md`).
| Evento | Datos adicionales |
|---|---|
| `BecaOtorgada` | `ofertaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `duracionEnPeriodos`, `compromisoExigido` |
| `BecaActivada` | `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `compromisoExigido` |
| `BecaSuspendida` | `suspensionId`, `becarioId`, `personaId`, `programaId`, `tipo`, `motivo`, `accionEsperada`, `fechaDeRevision` (`null` si indefinida), `revisionIndefinida` (bool) |
| `BecaReactivada` | `becarioId`, `personaId`, `programaId`, `periodoVigente`, `periodoAcademicoId` |
| `BecaRevocada` | `becarioId`, `personaId`, `programaId`, `causa`, `motivo` |
| `BecaConcluida` | `becarioId`, `personaId`, `programaId`, `periodo`, `periodoAcademicoId`, `causa`, `motivo` |
| `BecaRenovada` | `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `compromisoExigido` |

### 3. Idempotencia y orden
El manejador `BecaSuspendidaHandler` primero revisa `eventos_procesados` por clave `(manejador, evento_id)` y luego compara `versionDeEstado` con `becas_para_pagos.version_de_estado`; si es menor o igual, lo ignora. Si procede, actualiza la réplica (estado, datos de la suspensión, versión), carga **todos** los calendarios de la beca con desembolsos `Programado`s, llama a `DetenerProgramados` en cada uno y guarda, todo en una transacción local. Un evento que falla se reintenta (Hangfire).

### 4. Notificación a finanzas
`DesembolsoDetenido` sale por outbox; se propone que Comunicaciones agrupe los desembolsos de una misma beca en un solo aviso a finanzas (pendiente de incorporar al catálogo del Área 6).

### 5. Lado de `Beca` en `Ascenso.Seguimiento` (acuerdo A2)
- Endpoint: `POST /api/seguimiento/becas/{becaId}/suspender` (`Coordinador` + 2FA + alcance por programa). Payload: `{ motivo, accionEsperada, fechaDeRevision?, revisionIndefinida }`.
- Handler `SuspenderBeca`: verifica conflicto de interés (`IConflictoDeInteresPort`), bloquea `Beca`, construye `FechaDeRevision` (fecha futura o indefinida, INV-BEC-03) y `ContextoDeDecision`, invoca `Beca.Suspender(TipoDeSuspension.PorIncumplimientoORevision, ...)` (reutilizando `hu55`) y guarda con bitácora y outbox (`BecaSuspendida`).

## Risks / Trade-offs

- [Mientras llega `BecaSuspendida`, el Administrador podría confirmar un pago] → la HU-43 hace una consulta síncrona a Seguimiento y concilia los pagos posteriores al cambio de estado.
- [La versión de estado depende de que Seguimiento la publique siempre] → es un requisito del contrato; sin ella el desorden no se puede detectar.
- [Eventos perdidos] → entrega "al menos una vez" desde el outbox de Seguimiento.

## Migration Plan

Migración que agrega a `becas_para_pagos` los campos de la suspensión (motivo, acción esperada, fecha de revisión, tipo). Rollback: revertir la migración.

## Open Questions

- Incorporación de `DesembolsoDetenido` en el catálogo de Comunicaciones (`docs/ddd/area-6/15-eventos-de-dominio.md`, donde hoy `BecaSuspendida` solo notifica al Becario) y si el aviso a finanzas se agrupa por beca o por programa.