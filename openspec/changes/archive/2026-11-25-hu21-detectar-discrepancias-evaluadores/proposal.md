# Proposal: HU-21 Detectar discrepancias entre evaluadores

## Why

HU-20 dejó dentro de la consolidación el cálculo básico de discrepancias, pero todavía no explicita todos los criterios de HU-21 ni garantiza una única alerta al Coordinador con la lista completa al terminar cada consolidación. Además, el recálculo actual conserva cualquier discrepancia resuelta, cuando HU-21 FA-3 solo permite conservar sin reevaluar la resuelta por decisión justificada. Esta historia completa ese comportamiento para que ninguna postulación con evaluadores muy distantes pueda quedar en un ranking Emitido sin revisión.

## What Changes

- Durante la consolidación o el recálculo de un ranking Preliminar, calcular para cada postulación En evaluación la diferencia entre el mayor y el menor puntaje de sus evaluaciones Enviadas, sin incluir Anuladas, con dos decimales.
- Marcar **En discrepancia** únicamente cuando esa diferencia sea estrictamente mayor que el umbral de la rúbrica Congelada del ciclo; una diferencia igual o menor, o una sola evaluación por la excepción de evaluador único, no produce la marca.
- Persistir la discrepancia calculada y registrar un `DiscrepanciaDetectada` por postulación marcada, con postulación, puntajes, discrepancia y umbral, en la misma transacción de la consolidación.
- Mantener **En discrepancia como marca de la posición del ranking, no como estado de la postulación**: la postulación conserva el estado **En evaluación** y toda discrepancia sin resolver sigue bloqueando la emisión del ranking.
- Al recalcular, reevaluar la marca con las evaluaciones vigentes salvo que exista una resolución previa por `DecisionJustificada`; una resolución por `EvaluacionAdicional` no impide la nueva evaluación de la marca.
- Incorporar en `RankingConsolidado`, de forma aditiva y compatible, el resumen de las discrepancias pendientes detectadas en esa ejecución para que Comunicaciones pueda emitir **una sola alerta por consolidación** con la lista de postulaciones, su discrepancia y el umbral.
- Hacer explícita la marca `EnDiscrepancia` en la respuesta existente del ranking, sin crear endpoints nuevos ni modificar el estado de Postulaciones.
- Publicar ese resumen desde `Ascenso.Evaluacion` en el outbox transaccional (entrega en segundo plano sin que una falla de entrega revierta la consolidación) y documentar el contrato de consumo en `docs/ddd/area-6/15-eventos-de-dominio.md`, sin modificar ni implementar `Ascenso.Comunicaciones` dentro de este change.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `evaluacion`: se detallan la detección y persistencia de la marca En discrepancia, sus casos límite, el recálculo condicionado por la forma de resolución, la bitácora, la publicación atómica en outbox del resumen agregado para alertar al Coordinador y la invariante de que la postulación sigue En evaluación. Se complementan los requisitos de consolidación y emisión introducidos por HU-20; no se incorpora la resolución de discrepancias (HU-22) ni código de Comunicaciones (HU-62).

## Impact

- **Trazabilidad:** RF-09 (consolidación y ranking), RF-29 (notificaciones automáticas), RF-35 (bitácora) y RF-37 (acceso por tipo de usuario); HU-21 CA-21.1 a CA-21.5 y FA-1 a FA-3; reglas RN-09 y RN-03, con RD-07, RD-43, RD-81, RD-85, RD-86 ya documentadas y las nuevas **RD-87 a RD-90**.
- **RNF:** trazabilidad permanente; consistencia bajo concurrencia; procesamiento en segundo plano; confidencialidad y protección de datos personales.
- **Microservicios:**
  - `Ascenso.Evaluacion` (**modificado**): `Discrepancia`, `ServicioDeConsolidacion`, `Ranking`, el contrato aditivo de `RankingConsolidado`, el DTO de consulta del ranking y las pruebas de dominio, aplicación, integración y API real. La bitácora y el outbox existentes conservan la atomicidad y la entrega al menos una vez.
  - `Ascenso.Comunicaciones` (**sin cambios de código en este change**): `Ascenso.Evaluacion` publica el contrato por outbox y deja documentado el disparador en `docs/ddd/area-6/15-eventos-de-dominio.md` para su consumo cuando el Área 6 implemente HU-62, alineado con `D-A2-09` y HU-16 a HU-20.
  - Programas y Fondos (Área 3) y Postulaciones (Área 1) no se modifican: Evaluación no ejecuta ninguna transición de estado sobre la postulación ni cambia contratos externos.
- **Autonomía de despliegue y cierre:** `Ascenso.Evaluacion` es autónomo y se implementa, verifica (con PostgreSQL y Keycloak reales) y archiva de forma independiente, sin quedar bloqueado por el avance de HU-62 en el Área 6.
- **Compatibilidad:** no hay cambios BREAKING ni migración de base de datos prevista. Los eventos `DiscrepanciaDetectada` conservan su contrato; el resumen adicional se agrega a `RankingConsolidado` con valor vacío por omisión (y protección contra `null`) para mensajes anteriores. No se alteran las rutas ni la autorización JWT/2FA del ranking.
- **Documentación de referencia:** `docs/ddd/area-2/09-agregado-ranking.md`, `11-value-objects.md`, `12-servicios-fabricas-y-repositorios.md`, `13-eventos-de-dominio.md`, `15-consistencia-y-concurrencia.md`, `16-trazabilidad-reglas.md`, `18-decisiones-y-supuestos.md` y `docs/ddd/area-6/15-eventos-de-dominio.md`.
