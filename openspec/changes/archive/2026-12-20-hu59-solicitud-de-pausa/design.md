# Design: HU-59 Solicitar una pausa de la beca

## Context

Ver `proposal.md` y `specs/seguimiento/spec.md`. `SolicitudDePausa` es entidad interna del agregado `Beca` (`06`).

## Goals / Non-Goals

**Goals:** `Beca.SolicitarPausa`, `RetirarSolicitudDePausa`, validación de fechas y duración, justificante y aviso urgente.
**Non-Goals:** aprobar, rechazar o aplicar la pausa (HU-60).

## Decisions

Gestión de la Beca recibe y retira la solicitud. Programas aporta la duración máxima y Comunicaciones entrega los avisos.

### 1. `Beca.SolicitarPausa(solicitud, pausaMaxima, hoy, contexto)`
Exige estado `Activa`/`Renovada`, ninguna otra solicitud `Pendiente`, inicio no pasado, fin posterior al inicio, duración total (sumando extensiones aprobadas contiguas solicitadas antes de iniciar la pausa o tras reactivar) ≤ máximo del programa y justificante (INV-BEC-11, INV-BEC-12). La beca no cambia. Publica `PausaSolicitada`.

### 2. Justificante
`IAlmacenDeArchivos` guarda el justificante (formato validado) en una ruta privada generada por el servidor y vinculada a la beca, periodo y solicitud (CA-59.5).

### 3. Urgencia
Si el inicio es en menos de 3 días (configurable), el aviso al Coordinador se marca urgente (FA-5).

### 4. Retiro
`RetirarSolicitudDePausa(id, contexto)` solo mientras esté `Pendiente`; publica `SolicitudDePausaRetirada`.

### 5. API
| Método y ruta | Caso de uso | Autorización |
|---|---|---|
| `POST /api/seguimiento/mi-beca/pausas` (multipart) | `SolicitarPausa` | `Becario` |
| `DELETE /api/seguimiento/mi-beca/pausas/{id}` | `RetirarSolicitudDePausa` | `Becario` |
| `GET /api/seguimiento/mi-beca/pausas` | consulta de solicitudes y duración máxima | `Becario` |

### 6. Eventos
`PausaSolicitada`: `solicitudId`, `becaId`, `becarioId`, `personaId`, `programaId`, `coordinadorId`, `inicio`, `fin`, `urgente`, `instante`. `SolicitudDePausaRetirada`: `solicitudId`, `becaId`, `becarioId`, `personaId`, `programaId`, `coordinadorId`, `instante`. El justificante no viaja en el evento.

## Risks / Trade-offs

- [La duración máxima viene del programa] → `IConfiguracionDelPrograma`; si falta, se rechaza con un mensaje claro.
- [Extensiones] → la suma se calcula sobre las pausas aprobadas consecutivas de la beca.

## Migration Plan

Migración con `solicitudes_de_pausa`. Rollback: revertirla.

## Decisiones confirmadas

El máximo de D5 es `duracionMaximaDePausaEnDias`. Cada intervalo incluye inicio y fin y exige fin posterior al inicio. Se recorre toda la cadena de aprobadas contiguas en ambos sentidos. Hay contigüidad cuando el segundo inicio es el día siguiente al primer fin. Un día libre separa cadenas. Se rechazan solapamientos.

Sin D5 el POST devuelve 503, el GET conserva el historial con máximo indisponible y el DELETE sigue disponible. GET y POST requieren `becaId` en la consulta si hay varias becas. DELETE resuelve la solicitud por su identificador y titular. El JWT aporta la identidad. Una solicitud pendiente no impide concluir la beca y los estados finales son inmutables.

La urgencia se calcula al registrar con `Pausas:DiasDeAntelacionUrgente` (3 por defecto, 0 desactiva la urgencia). No se envían motivo ni justificante. La bitácora incluye las fechas originales también al retirar. Véanse los [contratos y compensación](../../../docs/ddd/area-5/15-decisiones-y-supuestos.md).
