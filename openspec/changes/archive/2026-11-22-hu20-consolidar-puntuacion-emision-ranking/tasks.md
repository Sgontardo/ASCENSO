# Tasks: HU-20 Consolidar las puntuaciones y emitir el ranking

Referencias:
- `design.md` (decisiones 1 a 8).
- `docs/ddd/area-2/09-agregado-ranking.md`, `11-value-objects.md`, `12-servicios-fabricas-y-repositorios.md`, `13-eventos-de-dominio.md`, `15-consistencia-y-concurrencia.md`.
- Reglas RD-80 a RD-86 en `16-trazabilidad-reglas.md` y `18-decisiones-y-supuestos.md`.
- Decisiones técnicas D-A2-01 a D-A2-10.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Todo se ejecuta sobre la solución `src/Evaluacion/Ascenso.Evaluacion.sln`.

## 1. Modelo de dominio documentado

- [x] 1.1 Actualizar el DDD del Área 2 para reflejar las decisiones de la HU-20 sin contradicciones con `design.md`:
  - 11: `Dinero` alineado con `D-A3-11` del Área 3 (moneda única, `decimal` no-negativo, máx. 2 decimales);
  - 13: eventos `RankingConsolidado`, `DiscrepanciaDetectada`, `RankingEmitido` y `PostulacionRechazada` (por puntaje mínimo);
  - 15: serialización de consolidación y emisión con `FOR UPDATE` sobre el ciclo;
  - 16 y 18: reglas implícitas RD-80 a RD-86 y decisiones de la HU-20.

## 2. Dominio: Dinero, consolidación, línea de corte y agregado Ranking

- [x] 2.1 Escribir pruebas unitarias de `Dinero`, `Puntaje.Promedio`, `Discrepancia` y `VigenciaDeListaDeEspera` y verificar que fallan (rojo):
  - `Dinero`: rechaza negativos y más de 2 decimales; acepta `100.000m` (igual a `100.00`); `Sumar`, `Restar`, `CabeEn`;
  - `Puntaje.Promedio`: CA-20.1 (`76,00` y `82,00` → `79,00`); redondeo `AwayFromZero` (`85,00`, `60,00`, `70,00` → `71,67`);
  - `Discrepancia.Entre`: 1 puntaje → null; 2+ puntajes → máx − mín; comparación estricta contra `UmbralDeDiscrepancia`;
  - `VigenciaDeListaDeEspera`: exige fecha futura respecto a `hoy`.
- [x] 2.2 Escribir pruebas unitarias de `ServicioDeConsolidacion` y `PoliticaDeLineaDeCorte` y verificar que fallan (rojo):
  - CA-20.1: consolida solo Enviadas (excluye Anuladas);
  - CA-20.2: orden descendente por puntaje y desempate determinístico por `RecibidaEn` fuera del corte (RD-83);
  - CA-20.3: corte por cupo (2 de 4 → 2 `DentroDelCorte`, 2 `ListaDeEspera`);
  - CA-20.4: corte por presupuesto (cupo 5, presupuesto 3.000, becas 1.000 → corte en 3);
  - CA-20.6 / RD-82: postulación bajo puntaje mínimo se separa antes del corte y no consume cupo ni presupuesto;
  - FA-3: empate de 2 o 3 postulaciones en el corte (por cupo o por presupuesto) → `CasoLimite` de tipo `Empate` con `CuposEnDisputa` correcto y todas las posiciones preservadas;
  - FA-4: presupuesto insuficiente con cupo restante → `CasoLimite` informativo `PresupuestoInsuficiente` y resto en `ListaDeEspera`;
  - FA-5: cupo 0 o presupuesto 0 → línea de corte en 0, todas las elegibles en `ListaDeEspera` y alerta.
- [x] 2.3 Escribir pruebas unitarias del agregado `Ranking` (`Consolidar`, `Recalcular`, `Emitir`) y verificar que fallan (rojo):
  - FA-1: periodo Abierto o NoIniciado → `Ranking.RevisionNoCerrada`;
  - consolidación con discrepancias → crea `Preliminar` con marcas, `RankingConsolidado` y `DiscrepanciaDetectada`;
  - FA-6: `Recalcular` sobre `Preliminar` actualiza posiciones/corte y registra `RankingConsolidado`;
  - CA-20.5 / FA-2: `Emitir` con discrepancias sin resolver → `Ranking.DiscrepanciasPendientes` listando postulaciones;
  - FA-3: `Emitir` con `Empate` sin resolver → `Ranking.EmpatesEnLineaDeCorte`;
  - RD-84: `Emitir` con `PresupuestoInsuficiente` informativo → se permite emitir;
  - CA-20.6: `Emitir` válido → estado `Emitido`, `RankingEmitido` (seleccionadas, lista de espera, vigencia) y `PostulacionRechazada` por cada `BajoPuntajeMinimo`;
  - CA-20.7: `Recalcular` o `Emitir` sobre `Emitido` → `Ranking.YaEmitido`, sin eventos.
- [x] 2.4 Implementar los Value Objects, servicios de dominio, agregado `Ranking`, eventos y errores en `Ascenso.Evaluacion.Domain` (incluyendo `CasoLimiteId` en `Identificadores.cs`). Verificar que pasan todas las pruebas de 2.1 a 2.3 y las anteriores (`Ascenso.Evaluacion.Domain.Tests`).

## 3. Aplicación: puertos, consolidación, emisión y consulta

- [x] 3.1 Definir los puertos (`IRankingRepository`, `ILecturaDeRanking`, `ICondicionesDelPrograma`) y DTOs (`RankingDto`, `PosicionEnRankingDto`, `CasoLimiteDto`, `RankingEmitidoDto`), registrar `ServicioDeConsolidacion` y `PoliticaDeLineaDeCorte` en `Application/DependencyInjection.cs`, y verificar con `dotnet build`.
- [x] 3.2 Escribir pruebas con NSubstitute e implementar `ConsolidarEvaluaciones` (comando, validador y handler):
  - CA-20.1..20.4: crea `Preliminar` y agrega al repositorio;
  - FA-6: si ya existe `Preliminar`, recalcula sin duplicar;
  - CA-20.7: si existe `Emitido` → `Ranking.YaEmitido`;
  - RD-46: ciclo de otro programa → `Ciclo.NoEncontrado`;
  - FA-1: ciclo sin revisión cerrada → `Ranking.RevisionNoCerrada`;
  - falla de `ICondicionesDelPrograma` → propaga error sin bloquear ni crear ranking;
  - RD-86: consulta Área 1 y Área 3 antes de `ObtenerParaModificar`.
- [x] 3.3 Escribir pruebas con NSubstitute e implementar `EmitirRanking` (comando, validador y handler):
  - emisión válida → devuelve `RankingEmitidoDto`;
  - vigencia pasada o igual a hoy → error de validación/negocio;
  - sin ranking preliminar → `Ranking.NoEncontrado`;
  - CA-20.5 y FA-3 propagados;
  - RD-46: ciclo de otro programa → `Ciclo.NoEncontrado`.
- [x] 3.4 Escribir pruebas con NSubstitute e implementar `ObtenerRanking` (consulta y handler):
  - devuelve `RankingDto` con `PuedeEmitirse`, cupo y presupuesto restantes, posiciones y casos límite;
  - sin ranking → `Ranking.NoEncontrado`;
  - RD-46 → `Ciclo.NoEncontrado`.
  Verificar que pasa completa `Ascenso.Evaluacion.Application.Tests`.

## 4. Infraestructura: persistencia, migración y ACL del Área 3

- [x] 4.1 Mapear `Ranking`, `PosicionEnRanking` y `CasoLimite` en `EvaluacionDbContext` y crear la migración `Hu20RankingYConsolidacion`. Actualizar `.env.example` (`AREA3_PROGRAMAS_URL`) y `appsettings.Development.json` (`CondicionesDelProgramaSimulado`).
- [x] 4.2 Implementar `RankingRepository`, `LecturaDeRanking`, `CondicionesDelProgramaHttp` y `CondicionesDelProgramaSimulado` (solo en Development/pruebas, validado en `Program.cs`).
- [x] 4.3 Escribir pruebas de integración con Testcontainers (PostgreSQL real):
  - persistencia de `Ranking` Preliminar, posiciones, discrepancias y casos límite;
  - recálculo (`FA-6`) reemplaza posiciones y casos límite limpiamente en PostgreSQL;
  - emisión persiste `Emitido`, `VigenciaListaDeEspera`, `RankingEmitido` y `PostulacionRechazada` en `bitacora` y `outbox` con actor `Coordinador`;
  - emisión rechazada no deja rastro en `bitacora`;
  - pruebas HTTP de `CondicionesDelProgramaHttp` (éxito y error).

## 5. API y autorización

- [x] 5.1 Implementar `RankingController` (`GET`, `POST /consolidacion`, `POST /emision`) con política `CoordinadorDelPrograma` y `ResultadoHttp.ARespuesta()`.
- [x] 5.2 Escribir pruebas de API (`WebApplicationFactory` + PostgreSQL en Testcontainers):
  - FA-1: consolidar con revisión abierta → 422;
  - CA-20.1..20.4 y FA-5: consolidación y consulta `GET /ranking`;
  - CA-20.5 y FA-3: emitir con discrepancia o empate sin resolver → 422 con detalle;
  - FA-4: presupuesto insuficiente no bloquea la emisión;
  - CA-20.6: emitir válido → 200, `RankingEmitido` y `PostulacionRechazada` en bitácora;
  - CA-20.7: recalcular o reemitir un ranking Emitido → 422;
  - autorización: Coordinador de otro programa → 403, Miembro del comité → 403, sin 2FA → 403, sin token → 401;
  - actualizar `SwaggerTests` verificando los 3 endpoints nuevos con esquema `Bearer`.

## 6. Verificación de la HU

- [x] 6.1 Comprobar cobertura 1:1 de todos los escenarios de `specs/evaluacion/spec.md` (CA-20.1 a CA-20.7, FA-1 a FA-6 y RD-80 a RD-86) y ejecutar `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln` en verde (incluyendo `ArchitectureTests` y `Integration.Tests`).
- [x] 6.2 Ejecutar `openspec.cmd validate hu20-consolidar-puntuacion-emision-ranking --strict` y verificar que pasa sin errores.
- [x] 6.3 Probar la API real con Docker (PostgreSQL + Keycloak + tokens reales con 2FA) mediante script `recorrido_hu20.py` fuera del repo, verificando consolidación, FA-1, CA-20.5/FA-3, emisión, CA-20.7 y bitácora en PostgreSQL; limpiar contenedores al terminar.

## Workflow follow-up

- Ejecutar `openspec.cmd archive hu20-consolidar-puntuacion-emision-ranking --yes` en la rama antes del PR (cuando Sergio lo indique).
- El commit, push, PR y merge los hace siempre Sergio.
