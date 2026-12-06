# Design: HU-56 Solicitar la renovación de la beca

## Context

Ver `proposal.md` y `specs/seguimiento/spec.md`. `Renovacion` es una entidad interna del agregado `Beca` (`06`).

## Goals / Non-Goals

**Goals:** `Beca.SolicitarRenovacion`, `RegistrarResultadoDeReserva`, ventana por evento, idempotencia y reserva asíncrona.
**Non-Goals:** aprobar o rechazar (HU-57); concluir (HU-58); el cálculo del compromiso del programa (Área 3).

## Decisions

### 1. `Beca.SolicitarRenovacion(periodoSiguiente, ventana, contexto)`
Exige estado `Activa`/`Renovada`, ventana abierta con la hora del servidor (`IReloj`), `PeriodosCubiertos < DuracionEnPeriodos` (la activación inicial cuenta como el primer periodo) y ninguna otra solicitud para el siguiente periodo (INV-BEC-07). La reserva nace `ReservaSolicitada` (INV-BEC-15) y se publica `RenovacionSolicitada`.

### 2. Reserva asíncrona
Manejadores idempotentes `(manejador, evento_id)` de `PresupuestoReservado` (→ `Reservado`) y `ReservaDePresupuestoRechazada` (→ `SinReserva`, advierte al Coordinador) llaman a `Beca.RegistrarResultadoDeReserva`. Si falta el costo del periodo siguiente, la reserva queda `MontoPendienteDeCalcular` y se alerta a la Dirección.

### 3. Ventana de renovación
El manejador de `VentanaDeRenovacionAbierta` guarda `VentanaDeRenovacion` (programa, periodo, desde, hasta) en `ventanas_de_renovacion`; el emisor (Área 3 o Área 7) queda por confirmar. La solicitud valida contra esa ventana.

### 4. API
| Método y ruta (`/api/seguimiento`) | Caso de uso | Autorización |
|---|---|---|
| `GET /mi-beca/renovacion` | estado de la ventana, periodo siguiente, monto estimado, periodos restantes, solicitud existente | `Becario` |
| `POST /mi-beca/renovacion` | `SolicitarRenovacion` | `Becario` |

El `becarioId` sale del token. 409 si la solicitud ya existe devuelve la existente.

### 5. Eventos
`RenovacionSolicitada`: `renovacionId`, `becaId`, `becarioId`, `personaId`, `programaId`, `periodo` (código del periodo siguiente), `periodoAcademicoId`, `montoSolicitado`, `instante` (alineado con `docs/ddd/area-5/10-eventos-de-dominio.md`). Se reutiliza para el reintento de reserva (HU-57 FA-2).

## Risks / Trade-offs

- [El monto estimado depende de un dato del Área 3] → se consulta por `IConfiguracionDelPrograma`; si falta, queda pendiente de calcular.
- [Dos solicitudes simultáneas] → bloqueo de la beca; la segunda ve la existente.

## Migration Plan

Migración con `renovaciones` y `ventanas_de_renovacion`. Rollback: revertirla.

## Open Questions

- Origen del monto estimado y del costo de matrícula de referencia (Área 3).
- Emisor de `VentanaDeRenovacionAbierta` (Área 3 o Área 7) y su payload.
- Acordar con el Área 3 (D6) si consumirá `RenovacionSolicitada` de forma asíncrona (usando `renovacionId` como `origenId`) o si Área 5 invocará `POST /api/programas/{id}/reservas`.
