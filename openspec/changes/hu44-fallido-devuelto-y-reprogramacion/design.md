# Design: HU-44 Registrar un desembolso fallido o devuelto y reprogramarlo

## Context

Ver `proposal.md` y `specs/desembolsos/spec.md`. Extiende `Ascenso.Desembolsos` (HU-40 a HU-43). Modelo: `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` (INV-CAL-07 a 09 y 13) y `10-eventos-de-dominio.md`.

Restricciones: el presupuesto es del Área 3 (por eventos); el estado de la beca se lee de la réplica `becas_para_pagos` (HU-42), porque reprogramar no mueve dinero.

## Goals / Non-Goals

**Goals:**
- Métodos `RegistrarFalla`, `RegistrarDevolucion` y `Reprogramar` en el agregado, con `Result`.
- Bandeja "Desembolsos por resolver".

**Non-Goals:**
- Confirmar pagos (HU-43) y el efecto de cambios de la beca (HU-45, 47, 48).
- Reintentar automáticamente un pago.

## Decisions

### 1. Métodos del agregado `CalendarioDeDesembolsos`
- `Result RegistrarFalla(DesembolsoId, MotivoDeFalla, DateTimeOffset fecha)`: solo desde Programado → `Desembolso.TransicionNoPermitida`; evento `DesembolsoFallido`.
- `Result RegistrarDevolucion(DesembolsoId, Dinero montoDevuelto, MotivoDeDevolucion, string referencia, DateTimeOffset fecha)`: solo desde Pagado; motivo obligatorio (`Desembolso.MotivoObligatorio`); `montoDevuelto ≤ pagado` (`Desembolso.DevolucionSuperaLoPagado`); evento `DesembolsoDevuelto`.
- `Result Reprogramar(DesembolsoId origen, DateTimeOffset nuevaFecha, Destinatario?, EstadoBecaParaPagos)`: solo sobre Fallido o Devuelto sin resolver; crea el nuevo (INV-CAL-09: Programado o Detenido) o cancela el pendiente si la beca no está vigente; valida el tope (INV-CAL-01); eventos `DesembolsoReprogramado` o `DesembolsoCancelado`.
- `IReadOnlyList<Desembolso> PendientesDeResolver()`.

El "resuelto" de un Fallido o Devuelto se deduce de que existe un desembolso con `DesembolsoOrigenId` igual a su id, o de su cancelación.

### 2. Presupuesto por eventos
`DesembolsoDevuelto(becaId, desembolsoId, monto)` y `DesembolsoCancelado(becaId, desembolsoId, monto, causa)` salen por outbox hacia el Área 3, que mueve desembolsado → comprometido y libera el comprometido, respectivamente.

### 3. Estado de la beca desde la réplica
`ReprogramarDesembolsoHandler` lee `becas_para_pagos` para armar `EstadoBecaParaPagos`. Si la réplica no tiene la beca, usa `IBecaOtorgadaPort` (respaldo HTTP por acordar con el Área 5, dueña de `Beca`). No hay consulta síncrona a Seguimiento porque no se mueve dinero.

### 4. Casos de uso y API
| Método y ruta (`/api/desembolsos`) | Caso de uso | Autorización |
|---|---|---|
| `POST /{desembolsoId}/falla` | `RegistrarFallaDeDesembolso` | `AdministradorFinanciero` |
| `POST /{desembolsoId}/devolucion` | `RegistrarDevolucion` | `AdministradorFinanciero` |
| `POST /{desembolsoId}/reprogramacion` | `ReprogramarDesembolso` | `AdministradorFinanciero` |
| `GET /por-resolver` | consulta `ObtenerDesembolsosPorResolver` | `AdministradorFinanciero` |

Behaviors y autorización iguales a las HU anteriores; errores `Desembolso.*` y `Calendario.TopeExcedido` → `422`.

### 5. Notificación al Becario
El manejador de `DesembolsoFallido` y `DesembolsoDevuelto` (outbox) publica hacia Comunicaciones el motivo y la acción esperada (verificar datos de pago, HU-41).

## Risks / Trade-offs

- [Devolución parcial: HU-44 no define el estado del resto] → se asume que queda Devuelto por el monto devuelto y el remanente se conserva como pagado (decisión 2 del DDD del Área 4, a confirmar).
- [Reprogramar al instante de un cambio de estado de la beca] → réplica eventualmente consistente; si el estado cambia después, el manejador de la HU-45/47/48 detiene o cancela el nuevo desembolso.
- [El Área 3 puede recibir `DesembolsoCancelado` antes que `DesembolsoPagado` de otro desembolso] → los consumidores son idempotentes y por beca.

## Migration Plan

Migración que agrega los campos de falla y devolución a `desembolsos`. Rollback: revertir la migración.

## Open Questions

- Devolución parcial (decisión 2 del DDD): ¿se divide el desembolso en dos o queda Devuelto por lo devuelto? Confirmar con el profesor.
- Contrato de `DesembolsoDevuelto` y `DesembolsoCancelado` con el Área 3, y si se conserva `IBecaOtorgadaPort` como respaldo HTTP con el Área 5.