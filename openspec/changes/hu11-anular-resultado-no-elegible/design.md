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

- Proyección `rankings_emitidos (cicloId, emitidoEn)` alimentada por `RankingEmitido` del Área 2, con consumidor idempotente (`eventos_procesados`).
- La proyección permite ocultar la acción cuando se conoce la emisión. Para confirmar una anulación, las Áreas 1 y 2 deben acordar un contrato que ordene anulación y emisión por ciclo aun cuando el evento llegue tarde. El bloqueo de la postulación solo protege cambios concurrentes al expediente.

Una lectura remota puntual deja una ventana entre leer y guardar. Si falla la coordinación, la postulación conserva su resultado y el Coordinador puede reintentar.

### 3. Endpoint

| Método y ruta | Política | Respuestas |
|---|---|---|
| `POST /postulaciones/{id}/anulacion-no-elegible` `{ justificacion, destino, fechaLimite? }` | `CoordinadorDelPrograma` | 200 nuevo estado; 400 justificación o fecha; 403 alcance o conflicto; 409 concurrencia; 422 `RankingEmitido`, `NoEsNoElegible` |

### 4. Inmutabilidad

La bitácora es de solo inserción con trigger (D-A1-05); no existe endpoint de edición ni borrado. Una prueba de integración intenta `UPDATE` y `DELETE` y espera error.

## Risks / Trade-offs

- [Uso excesivo de la excepción] → Mitigación: justificación obligatoria, bitácora permanente y visibilidad en reportería (Área 6).
- Un evento `RankingEmitido` retrasado se cubre con el contrato de coordinación, también durante reintentos.

## Migration Plan

Tabla `rankings_emitidos` (proyección).

## Open Questions

- Si la reapertura tiene un tope (por ejemplo, no más allá del inicio de la evaluación del comité).
- Acordar con Evaluación cómo incorporar una admisión confirmada antes de la emisión y qué hacer con reaperturas pendientes cuando se solicite emitir.
