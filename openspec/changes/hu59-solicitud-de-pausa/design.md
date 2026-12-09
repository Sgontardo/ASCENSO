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
`IAlmacenDeArchivos` guarda el justificante (formato validado) y devuelve `ReferenciaDeArchivo` asociada a la beca (CA-59.5).

### 3. Urgencia
Si el inicio es en menos de 3 días (configurable), el aviso al Coordinador se marca urgente (FA-5).

### 4. Retiro
`RetirarSolicitudDePausa(id, contexto)` solo mientras esté `Pendiente`; publica `SolicitudDePausaRetirada`.

### 5. API
| Método y ruta (prefijo objetivo `/api/becas`, sujeto a D13) | Caso de uso | Autorización |
|---|---|---|
| `POST /mi-beca/pausas` (multipart) | `SolicitarPausa` | `Becario` |
| `DELETE /mi-beca/pausas/{id}` | `RetirarSolicitudDePausa` | `Becario` |
| `GET /mi-beca/pausas` | consulta de solicitudes y duración máxima | `Becario` |

### 6. Eventos
`PausaSolicitada`: `solicitudId`, `becaId`, `becarioId`, `personaId`, `programaId`, `inicio`, `fin`, `urgente`, `instante`. `SolicitudDePausaRetirada`: `solicitudId`, `becaId`, `becarioId`, `personaId`, `programaId`, `instante`. El justificante no viaja en el evento.

## Risks / Trade-offs

- [La duración máxima viene del programa] → `IConfiguracionDelPrograma`; si falta, se rechaza con un mensaje claro.
- [Extensiones] → la suma se calcula sobre las pausas aprobadas consecutivas de la beca.

## Migration Plan

Migración con `solicitudes_de_pausa`. Rollback: revertirla.

## Open Questions

- Confirmar el acceso de servicio a la configuración de pausa máxima de Programas (D5).

- Si la pausa máxima se mide en meses calendario o en días.
- Qué cuenta como "extensión" cuando hay un hueco entre dos pausas (se asume pausas contiguas).
