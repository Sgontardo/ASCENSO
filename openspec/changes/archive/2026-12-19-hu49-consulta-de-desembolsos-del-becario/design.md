# Design: HU-49 Consultar mi calendario y el estado de mis desembolsos

## Context

Ver `proposal.md` y `specs/desembolsos/spec.md`. Es una consulta pura: no cambia agregados ni publica eventos. Usa el contexto de lectura y la réplica `becas_para_pagos` (HU-42, HU-45). Referencias: `docs/ddd/area-4/11-casos-de-uso.md`.

## Goals / Non-Goals

**Goals:**
- Consulta `ObtenerMisDesembolsos` con proyección directa a DTOs.
- Acceso estrictamente limitado al Becario del token.

**Non-Goals:**
- Pantallas de Next.js.
- Reportes financieros (HU-50).

## Decisions

### 1. Consulta de solo lectura (CQRS)
`ObtenerMisDesembolsosQuery(periodo?)` con un handler que usa el `DbContext` de solo lectura (`AsNoTracking`), sin pasar por los agregados. El `becarioId` sale de `IUsuarioActual` (claim provisional en `ClaimsDeAscenso`, pendiente de confirmar con el Área 7); la beca se resuelve por `becas_para_pagos.becario_id`, nunca por un parámetro.

### 2. DTO
`MisDesembolsosDto`: `periodo`, `montoAprobado`, `totalPagado` (Pagado − Devuelto), `pendiente` (Programado + Detenido), `estadoDeLaBeca`, `desembolsos[]` (fecha, monto, destinatario "yo"/"mi universidad", estado, fecha y referencia del pago, motivo y acción esperada cuando es Fallido o Devuelto) y `suspension?` (motivo, acción esperada, fecha de revisión, de la réplica) y `accionesPendientes[]` (registrar datos de pago, esperar compromiso). Nunca incluye números de cuenta.

### 3. API
| Método y ruta (`/api/desembolsos`) | Caso de uso | Autorización |
|---|---|---|
| `GET /mi-beca/desembolsos?periodo=` | consulta `ObtenerMisDesembolsos` | `Becario` |

Un `periodo` que no corresponde a una beca del Becario responde `404`; cualquier intento de pasar un id ajeno se ignora porque no hay parámetro de beca.

## Risks / Trade-offs

- [La réplica puede estar atrasada en el estado de la beca] → es solo informativa; los pagos se verifican aparte (HU-43).
- [El motivo de la suspensión viene del evento de Seguimiento] → si falta, se muestra solo el estado.
- [Periodos sin calendario] → la consulta devuelve una lista vacía con las acciones pendientes.

## Migration Plan

No requiere migración. Rollback: no aplica.

## Open Questions

- Si el Becario con varias becas debe elegir una (el PRD permite varias a lo largo del tiempo).
- Confirmar con el Área 7 el claim que identifica al Becario (`becarioId` vs. `sub = UsuarioId`; ver `docs/ddd/area-7/19-decisiones-y-supuestos.md`, §3).