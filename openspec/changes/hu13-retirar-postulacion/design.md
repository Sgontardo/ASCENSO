# Design: HU-13 Retirar voluntariamente una postulación

## Context

Ver `proposal.md` (Why) y `specs/postulaciones/spec.md` (requisitos). Se ejecuta desde el detalle de HU-12 y compite con los procesos de HU-07 y HU-10.

Modelo de referencia:
- `docs/ddd/area-1/08-agregado-postulacion.md` (transiciones `Recibida → Retirada`, `EnVerificacion → Retirada`; invariante 9).
- `15-consistencia-y-concurrencia.md` (retiro simultáneo al cierre y mientras pasa a En evaluación).

## Goals / Non-Goals

**Goals:**
- `Postulacion.Retirar(motivo?, ahora)` con estado terminal.
- Serialización con los procesos programados.

**Non-Goals:**
- Retirar después de iniciada la evaluación o deshacer un retiro.

## Decisions

### 1. Comportamiento

- `Retirar(motivo, postulante, ahora)` exige `Recibida` o `EnVerificacion`; agrega `CambioDeEstado` y emite `PostulacionRetirada(postulacionId, estadoPrevio, motivo, avisarCoordinador = estadoPrevio == EnVerificacion, programaId, personaId)`.
- `Retirada` no tiene transiciones salientes en `EstadoPostulacion` (CA-13.3).
- El índice único parcial de HU-05 excluye `Retirada`, así se puede crear otra postulación en el ciclo (RD-136).

**Patrones:** Aggregate, State.

### 2. Concurrencia

- `RetirarPostulacion` carga la postulación con `SELECT … FOR UPDATE`, igual que el cierre (HU-07) y la completitud (HU-10). Quien llega segundo ve el estado ya cambiado: si es la confirmación de retiro y su estado esperado ya cambió, recibe un conflicto (409) con el estado actual (CA-13.4); si es el proceso, omite la postulación Retirada.

### 3. Endpoint

| Método y ruta | Política | Respuestas |
|---|---|---|
| `POST /mis-postulaciones/{id}/retiro` `{ estadoEsperado, motivo? }` | `Postulante` (dueño) | 200 Retirada; 400 motivo largo; 404 ajena; 409 si cambió el estado esperado; 422 si el estado actual no admite retiro |

La confirmación con advertencia es de la interfaz; el servicio no necesita un segundo paso.

### 4. Publicación e historial

El retiro, el historial de estados, la bitácora y el evento de salida se confirman juntos. El evento `PostulacionRetirada` lleva los identificadores y fechas para actualizar el historial de Programas. En esa proyección, los eventos de recepción o verificación que lleguen tarde no revierten una Retirada. El aviso al coordinador usa `programaId` y `avisarCoordinador` a través del destino de integración habitual.

## Risks / Trade-offs

- [Retiro por error] → Mitigación: diálogo de confirmación con advertencia de irreversibilidad.

## Migration Plan

Sin cambios de esquema.

## Open Questions

- Si el motivo de retiro debe elegirse de una lista para la reportería; se asume texto libre opcional.
