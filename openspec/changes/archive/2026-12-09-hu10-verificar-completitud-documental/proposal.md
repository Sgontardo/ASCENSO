# Proposal: HU-10 Verificar automáticamente la completitud documental

## Why

Al vencer la fecha límite de subsanación hay que decidir qué postulaciones llegan al comité. RN-15 prohíbe pasar a evaluación una postulación a la que le falte un documento obligatorio, y RF-04 pide marcar No elegible las incompletas con su motivo, sin ocupar tiempo del comité. La decisión D-02 limita la verificación a la completitud documental: promedio e ingreso los considera el comité.

## What Changes

- Al vencer la fecha límite de subsanación del ciclo, un proceso programado toma cada postulación **En verificación** y aplica `PoliticaCompletitudDocumental`: cada obligatorio debe tener una versión vigente Cargada o Aprobada; un obligatorio Rechazado sin reemplazo cuenta como faltante (CA-10.2).
- Completa → **En evaluación**, `PostulacionEnEvaluacion` y aviso al postulante (CA-10.1). Un opcional Rechazado no bloquea (CA-10.3).
- Incompleta → **No elegible** con el motivo "Documentación incompleta" y la lista de documentos faltantes o rechazados, `PostulacionNoElegible` y aviso al postulante (FA-1, CA-10.4).
- Un obligatorio Cargado sin revisar cuenta como presente; se avisa al Coordinador qué documentos pasaron sin revisión (FA-2).
- Las Retiradas no se procesan (FA-3); el proceso es idempotente y reanudable (FA-4, RD-124). Nada cambia antes del vencimiento (CA-10.6) y una Recibida nunca salta a En evaluación (CA-10.7).
- Las postulaciones con subsanación reabierta (HU-11) se procesan al vencer su fecha propia (RD-130).
- Al terminar el ciclo, el Coordinador recibe un resumen con cuántas pasaron y cuántas quedaron No elegible (RD-131).
- Se exponen al Área 2 las postulaciones En evaluación y su expediente; las No elegible nunca aparecen al comité (CA-10.5).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `postulaciones`: agrega la resolución de la completitud documental y la entrega de postulaciones En evaluación al Área 2.

## Impact

- **Trazabilidad:**
  - RF-04 (verificación y No elegible con motivo) y RF-03.
  - HU-10: CA-10.1 a CA-10.7 y FA-1 a FA-4; decisión D-02.
  - Reglas RN-15, RN-26, RN-03.
  - Reglas implícitas nuevas: RD-130 y RD-131 (más RD-124 de HU-07).
  - RNF de confiabilidad (proceso reanudable), confidencialidad (expediente solo En evaluación) y rendimiento.
  - Bitácora: `PostulacionEnEvaluacion`, `PostulacionNoElegible` (motivo, documentos, actor Sistema).
- **Microservicios:**
  - `Ascenso.Postulaciones` (modificado): `PoliticaCompletitudDocumental`, caso de uso `ResolverCompletitud`, trabajo de Hangfire, endpoints internos para el Área 2.
  - Evaluación (Área 2): consume `PostulacionEnEvaluacion`, `GET /ciclos/{cicloId}/postulaciones?estado=EnEvaluacion` y `GET /postulaciones/{id}/expediente`.
  - Comunicaciones y Reportería (Área 6): consumen `PostulacionEnEvaluacion`, `PostulacionNoElegible` y el resumen del ciclo.
- **Documentación de referencia:** `docs/ddd/area-1/09-procesos-programados-y-verificacion-documental.md`, `08-agregado-postulacion.md`, `12-servicios-fabricas-y-repositorios.md` (`PoliticaCompletitudDocumental`), `03-bounded-context-y-context-map.md` (relación con el Área 2).
