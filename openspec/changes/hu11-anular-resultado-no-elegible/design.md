# Design: HU-11 Anular el resultado No elegible en un caso límite

## Context

Ver `proposal.md` (Why) y `specs/postulaciones/spec.md` (requisitos). Opera sobre los No elegible de HU-10 y depende del ranking del Área 2.

Modelo de referencia:
- `docs/ddd/area-1/08-agregado-postulacion.md` (transiciones `NoElegible → EnEvaluacion` y `NoElegible → EnVerificacion`, invariante 10).
- `12-servicios-fabricas-y-repositorios.md` (`PoliticaAnulacionNoElegible`, `RankingPort`), `15-consistencia-y-concurrencia.md` (anulación mientras se emite el ranking) y la decisión D-08.

## Goals / Non-Goals

**Goals:**
- `AnularNoElegible` con sus dos destinos.
- Proyección local del ranking emitido.
- Integración de la fecha propia con HU-08, HU-09 y HU-10.

**Non-Goals:**
- Emitir el ranking (Área 2, HU-20).
- Admitir después del ranking.

## Decisions

### 1. Comportamiento del agregado

- `AnularNoElegible(justificacion, destino, fechaNueva?, coordinador, rankingEmitido, ahora)`:
  - exige `NoElegible`, `!rankingEmitido`, `Justificacion` válida;
  - `Admitir` → `EnEvaluacion`;
  - `Reabrir` → exige `fechaNueva > ahora`; `SubsanacionPropia = fechaNueva`; `EnVerificacion`; limpia `MotivoNoElegible` y conserva documentos (RD-133).
- `PoliticaAnulacionNoElegible` concentra las precondiciones para dar mensajes claros.
- Evento `ResultadoNoElegibleAnulado(postulacionId, coordinadorId, justificacion, destino, estadoAnterior, estadoNuevo, fechaNueva?)`; con `Admitir` se publica además `PostulacionEnEvaluacion` para que el Área 2 la incluya.

**Patrones:** Aggregate, State, Policy.

### 2. Ranking emitido (RD-132, D-A1-10)

- Antes de confirmar la emisión, Evaluación solicita `POST /ciclos/{cicloId}/ranking/reserva-de-emision` con los identificadores del programa y de las postulaciones del preliminar.
- Postulaciones toma el mismo bloqueo de ciclo para reservar o anular. La reserva exige que finalice HU-10, que no haya postulaciones En verificación y que el preliminar contenga los expedientes actualmente En evaluación. Una admisión anterior a la reserva exige actualizar el preliminar.
- La reserva es persistente. Si se pierde la respuesta o la transacción de Evaluación revierte, se reintenta la emisión en el mismo ciclo. El coordinador ve la emisión en curso mientras la reserva no tenga confirmación.
- El outbox de Evaluación envía `RankingEmitido` a `POST /integracion/eventos/ranking-emitido`. Postulaciones actualiza `rankings_emitidos` en la misma transacción que registra el evento en `eventos_procesados`.
- Si todavía no llegó el evento, Postulaciones consulta `GET /api/evaluacion/ciclos/{cicloId}/ranking/emitido` antes de confirmar una anulación, también para ciclos emitidos antes de este cambio. Si falla la consulta, devuelve un error que permite reintentar. Los contratos internos requieren cuentas de servicio autorizadas.

### 3. Endpoint

| Método y ruta | Política | Respuestas |
|---|---|---|
| `POST /postulaciones/{id}/anulacion-no-elegible` `{ justificacion, destino, fechaLimite?, version? }` | `CoordinadorDelPrograma` | 200 nuevo estado, 400 entrada inválida, 403 alcance o conflicto, 409 concurrencia o reserva activa, 422 ranking emitido o estado inválido, 503 consulta del ranking no disponible |

### 4. Inmutabilidad

La bitácora es de solo inserción con trigger (D-A1-05); no existe endpoint de edición ni borrado. Una prueba de integración intenta `UPDATE` y `DELETE` y espera error.

## Risks / Trade-offs

- [Uso excesivo de la excepción] → Mitigación: justificación obligatoria, bitácora permanente y visibilidad en reportería (Área 6).
- Un evento `RankingEmitido` retrasado se cubre con el contrato de coordinación, también durante reintentos.

## Migration Plan

- Crear `rankings_emitidos` con `reserva_desde` y `emitido_en`. Se reutiliza `fecha_limite_propia`.
- Desplegar los dos servicios y configurar sus cuentas de servicio según `.env.example`. Habilitar la anulación cuando todas las instancias de Evaluación que emiten rankings estén en la versión que solicita la reserva.

## Open Questions

- Si la reapertura tiene un tope (por ejemplo, no más allá del inicio de la evaluación del comité).
- Acordar con Evaluación cómo asignar evaluadores a expedientes admitidos cuando el comité ya cerró su revisión. La reserva impide confirmar rankings con un preliminar desactualizado.
