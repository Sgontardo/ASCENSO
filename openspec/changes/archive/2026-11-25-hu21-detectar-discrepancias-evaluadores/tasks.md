# Tasks: HU-21 Detectar discrepancias entre evaluadores

Referencias:
- `proposal.md`, `design.md` (decisiones 1 a 6, `RD-87` a `RD-90`) y `specs/evaluacion/spec.md`.
- `docs/ddd/area-2/09-agregado-ranking.md`, `11-value-objects.md`, `12-servicios-fabricas-y-repositorios.md`, `13-eventos-de-dominio.md`, `16-trazabilidad-reglas.md`, `18-decisiones-y-supuestos.md` y `docs/ddd/area-6/15-eventos-de-dominio.md` (actualizados en planificación).

En cada grupo, las pruebas se escriben antes del código que falta (TDD: rojo → verde → refactor). Los cálculos heredados de HU-20 se cubren primero con pruebas de caracterización: no se fuerza un rojo artificial cuando el comportamiento ya existe. No se implementará ninguna función de HU-22 ni código de `Ascenso.Comunicaciones` (Área 6 / HU-62).

## 1. Dominio: cálculo, recálculo FA-3 y contrato de eventos

- [x] 1.1 Agregar pruebas de caracterización para CA-21.1 (85,00 y 60,00 → 25,00 y marca), CA-21.2 (80,00 y 60,00 → sin marca), CA-21.3 (70,00, 75,00 y 95,00 → 25,00), FA-1, FA-2 (un puntaje → sin discrepancia), exclusión de Anuladas y redondeo a dos decimales. Añadir las pruebas rojas de FA-3 (`RD-87`) sobre `ServicioDeConsolidacion` y `Ranking.Recalcular`: `DecisionJustificada` se conserva sin nuevo `DiscrepanciaDetectada`, mientras `EvaluacionAdicional` (y cualquier otra forma) se reevalúa con los puntajes vigentes; añadir también pruebas rojas para `RankingConsolidado.Discrepancias` (`RD-88`). Verificar que las pruebas nuevas de FA-3 y resumen fallan antes de corregir el dominio.
- [x] 1.2 Centralizar `Discrepancia.FormaDecisionJustificada` y `Discrepancia.EsDecisionJustificada`; ajustar `ServicioDeConsolidacion` para conservar una previa solo cuando `EsDecisionJustificada` es verdadero (sin nuevos estados, enums, métodos de HU-22 ni dependencias de infraestructura). Implementar `ResumenDeDiscrepancia` y la propiedad aditiva null-safe `RankingConsolidado.Discrepancias` en `Ranking.AplicarConsolidacion` usando el mismo conjunto que `CantidadDeDiscrepancias` y `DiscrepanciaDetectada`. Verificar en verde con `dotnet test src/Evaluacion/tests/Ascenso.Evaluacion.Domain.Tests/Ascenso.Evaluacion.Domain.Tests.csproj`.

## 2. Aplicación y serialización: `EnDiscrepancia` y compatibilidad JSON

- [x] 2.1 Escribir pruebas rojas en `Ascenso.Evaluacion.Application.Tests` para: `PosicionEnRankingDto.EnDiscrepancia` verdadero únicamente con discrepancia sin resolver (`RD-90`) y falso cuando está dentro del umbral o resuelta; consolidación/consulta devolviendo `EnDiscrepancia` coherente; deserialización de `RankingConsolidado` desde JSON antiguo sin `"discrepancias"` y con `"discrepancias": null` devolviendo lista vacía no nula (`RD-89`), y ida/vuelta JSON del formato nuevo sin pérdida de datos (comparando colecciones por equivalencia/contenido). Verificar el rojo antes de modificar DTOs.
- [x] 2.2 Agregar `EnDiscrepancia` en `PosicionEnRankingDto` y `RankingDto.Desde` derivado de `TieneDiscrepanciaSinResolver` (actualizando comentarios XML/Swagger y constructores posicionales en pruebas existentes si aplica, sin columna nueva ni cambios en el handler). Verificar en verde las suites de `Domain.Tests` y `Application.Tests`.

## 3. Integración y API: PostgreSQL, bitácora, outbox y endpoints

- [x] 3.1 Agregar pruebas PostgreSQL/Testcontainers en `RankingPersistenciaTests`: persistencia de marcas y diferencias, una bitácora `DiscrepanciaDetectada` por postulación con puntajes, diferencia y umbral, un único `RankingConsolidado` en outbox con resumen coherente de ambas postulaciones (CA-21.4), ausencia de registros al igualar el umbral, rollback completo de consolidación y marcas si falla la bitácora, tolerancia a fallo temporal del despachador de outbox (`DespachadorDeOutbox`) conservando consolidación/marcas y mensaje pendiente para reintento, y recálculo sembrado con `DecisionJustificada` vs `EvaluacionAdicional`. Verificar en verde `RankingPersistenciaTests`.
- [x] 3.2 Agregar o completar pruebas HTTP en `RankingApiTests` para CA-21.1, CA-21.2, CA-21.3 y CA-21.5: `enDiscrepancia` y `discrepancia` en `POST /ranking/consolidacion` y `GET /ranking`, postulación que conserva estado `En evaluación`, bloqueo de emisión con discrepancia pendiente y autorización 401/403/404 (`amr: otp` y alcance por programa). Verificar `RankingApiTests` en verde.

## 4. Verificación integral, API real con Docker y validación OpenSpec

- [x] 4.1 Levantar o verificar Docker local (PostgreSQL + Keycloak + tokens reales con `amr: otp` y rol Coordinador) y ejecutar un recorrido E2E contra la API real probando: umbral 20,00; casos 85,00/60,00 (marca), 80,00/60,00 (sin marca) y 70,00/75,00/95,00 (marca); dos postulaciones marcadas en una misma consolidación; bloqueo de emisión y `enDiscrepancia` en consulta; verificando las filas reales en `bitacora` (`DiscrepanciaDetectada`) y `outbox` (`RankingConsolidado` con ambas en `discrepancias`). Limpiar cualquier dato o script temporal al terminar sin dejar secretos.
- [x] 4.2 Contrastar cobertura 1:1 de cada escenario de `specs/evaluacion/spec.md` (CA-21.1 a CA-21.5, FA-1 a FA-3, bitácora atómica, compatibilidad JSON, outbox y fallo de despacho), ejecutar la solución completa `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln` (incluidas las pruebas de arquitectura) y verificar que no se crearon migraciones EF Core ni código de HU-22 o Comunicaciones.
- [x] 4.3 Ejecutar `openspec.cmd validate hu21-detectar-discrepancias-evaluadores --strict`, `openspec.cmd status --change hu21-detectar-discrepancias-evaluadores` y `git diff --check`. Entregar el resumen de verificación y estado del cambio sin iniciar otra historia.

## Workflow follow-up

- Archivar el cambio con `openspec.cmd archive hu21-detectar-discrepancias-evaluadores --yes` cuando Sergio lo indique tras completar la implementación y verificación.
- El commit, push, PR y merge los realiza Sergio.
