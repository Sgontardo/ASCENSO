# Design: HU-45 (lado financiero) Detener los desembolsos de una beca suspendida

## Context

Ver `proposal.md` y `specs/desembolsos/spec.md`. Extiende `Ascenso.Desembolsos`. Esta es la primera HU de este servicio que **reacciona a un evento de otro microservicio**; las HU-47 y HU-48 (lado financiero) reutilizan su patrón. Modelo: `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` (INV-CAL-10) y `10-eventos-de-dominio.md`.

Restricción: Seguimiento (Área 5) es dueño del estado de la beca; este servicio no lo cambia, solo reacciona.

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
Todos incluyen `becaId`, `versionDeEstado` (entero creciente por beca) e `instante`.
| Evento | Datos adicionales |
|---|---|
| `BecaOtorgada` | `programaId`, `universidadId`, `periodo`, `montoAprobadoDelPeriodo`, `compromisoExigido` |
| `BecaActivada` | `periodo`, `montoAprobadoDelPeriodo` |
| `BecaSuspendida` | `motivo`, `accionEsperada`, `fechaDeRevision?` (o indefinida), `tipo` |
| `BecaReactivada` | `periodoVigente` |
| `BecaRevocada` | `causa` |
| `BecaConcluida` | `causa` |
| `BecaRenovada` | `periodo`, `montoAprobadoDelPeriodo` |

### 3. Idempotencia y orden
El manejador `BecaSuspendidaHandler` primero revisa `eventos_procesados` (por id de evento) y luego compara `versionDeEstado` con `becas_para_pagos.version_de_estado`; si es menor o igual, lo ignora. Si procede, actualiza la réplica (estado, datos de la suspensión, versión), carga el calendario del periodo vigente, llama a `DetenerProgramados` y guarda, todo en una transacción local. Un evento que falla se reintenta (Hangfire).

### 4. Notificación a finanzas
`DesembolsoDetenido` sale por outbox; se propone que Comunicaciones agrupe los desembolsos de una misma beca en un solo aviso a finanzas (pendiente de incorporar al catálogo del Área 6).

## Risks / Trade-offs

- [Mientras llega `BecaSuspendida`, el Administrador podría confirmar un pago] → la HU-43 hace una consulta síncrona a Seguimiento y concilia los pagos posteriores al cambio de estado.
- [La versión de estado depende de que Seguimiento la publique siempre] → es un requisito del contrato; sin ella el desorden no se puede detectar.
- [Eventos perdidos] → entrega "al menos una vez" desde el outbox de Seguimiento.

## Migration Plan

Migración que agrega a `becas_para_pagos` los campos de la suspensión (motivo, acción esperada, fecha de revisión, tipo). Rollback: revertir la migración.

## Open Questions

- Contrato definitivo de `BecaSuspendida` con el Área 5 (campos y `versionDeEstado`).
- Incorporación de `DesembolsoDetenido` en el catálogo de Comunicaciones (`docs/ddd/area-6/15-eventos-de-dominio.md`, donde hoy `BecaSuspendida` solo notifica al Becario) y si el aviso a finanzas se agrupa por beca o por programa.