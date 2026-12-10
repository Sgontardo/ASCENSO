# Proposal: HU-11 Anular el resultado No elegible en un caso límite

## Why

La completitud automática (HU-10) puede excluir a un postulante por una causa que no corresponde: un documento entregado por otro medio autorizado, un rechazo erróneo o una causa de fuerza mayor. RF-04 permite al Coordinador revisar esos casos límite; RN-03 exige que la excepción quede justificada en la bitácora y RN-26 la acota a transiciones explícitas.

## What Changes

- El Coordinador responsable, con verificación en dos pasos y sin conflicto de interés con el postulante, abre una postulación **No elegible** y ve su motivo y documentos (FA-5).
- **Anular resultado No elegible** exige justificación (FA-2, CA-11.3) y un destino:
  - **Admitir a evaluación** → En evaluación (CA-11.1);
  - **Reabrir subsanación** con una fecha límite propia futura → En verificación, con los documentos conservados (CA-11.2, FA-1, FA-4, RD-133).
- Se registra `ResultadoNoElegibleAnulado` con Coordinador, justificación, destino, estados anterior y nuevo y fecha nueva si aplica; la entrada es inmutable (CA-11.5).
- Se notifica al postulante el nuevo estado y lo que debe hacer.
- Solo antes de que se emita el ranking del ciclo (Área 2) (CA-11.4, FA-3, RD-132). Una postulación reabierta que vuelve a quedar No elegible puede anularse de nuevo (RD-134).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `postulaciones`: agrega la anulación del resultado No elegible con admisión o reapertura de la subsanación.

## Impact

- **Trazabilidad:**
  - RF-04 (revisión de casos límite); RF-29 (notificación).
  - HU-11: CA-11.1 a CA-11.5 y FA-1 a FA-5.
  - Reglas RN-02, RN-03, RN-26 (transición de excepción); decisión D-08.
  - Reglas implícitas nuevas: RD-132 a RD-134.
  - RNF de auditoría y seguridad.
  - Bitácora: `ResultadoNoElegibleAnulado` (Coordinador, justificación, destino, fecha límite nueva si aplica).
- **Microservicios:**
  - `Ascenso.Postulaciones` (modificado): método `AnularNoElegible`, proyección local `rankings_emitidos` alimentada por `RankingEmitido`.
  - Evaluación (Área 2): publica `RankingEmitido(CicloId, ProgramaId, …)`; recibe `PostulacionEnEvaluacion` de las admitidas.
  - Comunicaciones (Área 6): consume `ResultadoNoElegibleAnulado` (y abre el plazo de la subsanación reabierta).
- **Documentación de referencia:** `docs/ddd/area-1/08-agregado-postulacion.md` (invariante 10), `12-servicios-fabricas-y-repositorios.md` (`PoliticaAnulacionNoElegible`, `RankingPort`), `15-consistencia-y-concurrencia.md`.
