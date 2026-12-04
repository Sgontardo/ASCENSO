# Tasks: HU-23 Resolver empates y casos límite en la línea de corte

Referencias:
- `proposal.md`, `specs/evaluacion/spec.md` y `design.md` (decisiones 1 a 7, `RD-96` a `RD-101`).
- `docs/ddd/area-2/09-agregado-ranking.md`, `11-value-objects.md`, `13-eventos-de-dominio.md`, `14-casos-de-uso.md`, `15-consistencia-y-concurrencia.md`, `16-trazabilidad-reglas.md` y `18-decisiones-y-supuestos.md` (actualizados en planificación).

En cada grupo, las pruebas nuevas se escriben **antes** del código que falta (TDD: rojo → verde → refactor). Cada prueba de aceptación lleva su CA, FA o RD en el nombre. Todo el trabajo se limita a `src/Evaluacion`, sus pruebas y la documentación indicada; no se implementan pantallas Next.js ni código en otras áreas (HU-23 no emite notificaciones).

## 1. Línea base y caracterización de dominio

- [x] 1.1 Ejecutar como línea base `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln --no-restore` y verificar que los documentos DDD actualizados en planificación (`09`, `11`, `13`, `14`, `15`, `16` y `18`) coinciden con `design.md`.

## 2. Dominio: `PoliticaDeLineaDeCorte`, `Ranking.ResolverCasoLimite` y `CasoLimiteResuelto`

- [x] 2.1 Escribir pruebas rojas en `Ascenso.Evaluacion.Domain.Tests` para: ajuste de `PoliticaDeLineaDeCorte` en empate limitado por presupuesto (`CuposEnDisputa` realizable); `CA-23.1` (3 empatados con 78,50 y 1 cupo → 1 en `DentroDelCorte`, 2 encabezando `ListaDeEspera` en el orden indicado, `LineaDeCorte` actualizada y `CasoLimiteResuelto` completo); `CA-23.2` / `FA-2` (cantidad distinta de `N`, repetidos o ajenos al empate); `CA-23.3` / `FA-3` (justificación vacía/espacios devuelve `"Es obligatorio justificar la decisión final"` sin mutar ni registrar evento); `FA-5` (selección excede presupuesto restante indicando monto disponible); `CA-23.4` y `FA-1` (`PresupuestoInsuficiente` eligiendo posterior de 700 con 1.000 primero en `ListaDeEspera`, o dejando cupo sin asignar con justificación); `FA-4` (conflicto del decisor con alguno de los involucrados); `CA-23.5` (Jefatura aceptada y miembro sin jefatura rechazado); rechazo en ranking `Emitido` o caso ya resuelto; permutación inválida en `ordenListaDeEspera`; y `CA-23.6` (bitácora completa de `CasoLimiteResuelto` sin eventos de notificación). Verificar el rojo antes de modificar dominio.
- [x] 2.2 Implementar `SeleccionJustificada`, `ResolucionDeCasoLimite`, `CasoLimite.MarcarResuelto`, ajuste de `PoliticaDeLineaDeCorte`, `CasoLimiteResuelto`, `RankingErrors` (incluido `"Es obligatorio justificar la decisión final"`) y `Ranking.ResolverCasoLimite` cumpliendo `RD-96` a `RD-100`. Verificar verde las pruebas de 2.1 y toda la suite de `Domain.Tests` (incluyendo regresión de HU-20, HU-21 y HU-22).

## 3. Aplicación: consulta, comando CQRS, `ResolutorDeDecisor` y serialización

- [x] 3.1 Escribir pruebas rojas en `Ascenso.Evaluacion.Application.Tests` para `ObtenerCasoLimite`: detalle de `Empate` (evaluaciones con comentarios, monto, `N` cupos), detalle de `PresupuestoInsuficiente` (`FA-1`: postulación que no cabe, presupuesto restante y candidatas posteriores que sí caben), ciclo de otro programa (404) y `FA-4` (conflicto en Área 7 para Coordinador o en ciclo para Jefatura → 403 sin revelar datos). Verificar el rojo.
- [x] 3.2 Escribir pruebas rojas en `Ascenso.Evaluacion.Application.Tests` para `ResolverCasoLimite` y `ResolutorDeDecisor`: Coordinador responsable habilitado, Jefatura activa habilitada (`CA-23.5`), miembro sin jefatura denegado (`403`), conflicto del Coordinador o de la Jefatura (`FA-4`), validadores, consultas externas antes de tomar `CicloDeEvaluacion` con `FOR UPDATE` (`RD-101`), actualización de `RankingDto` tras resolver y serialización JSON completa de `CasoLimiteResuelto` (`CA-23.6`). Verificar el rojo.
- [x] 3.3 Implementar `ResolutorDeDecisor`, `ObtenerCasoLimite` (consulta y DTOs), `ResolverCasoLimite` (comando, validador y handler) y ampliar `CasoLimiteDto` en `RankingDtos.cs` si requiere metadatos de resolución; actualizar `ObtenerRankingHandler` para admitir `ResolutorDeDecisor` (Coordinador responsable o Jefatura activa). Verificar en verde todas las pruebas de `Domain.Tests` y `Application.Tests`.

## 4. Infraestructura: mapeo EF Core, migración aditiva y concurrencia PostgreSQL

- [x] 4.1 Escribir pruebas de integración PostgreSQL/Testcontainers en rojo en `Ascenso.Evaluacion.Integration.Tests` (`CasosLimitePersistenciaTests`): migración aditiva en `evaluacion.caso_limite`, ida y vuelta de `ResolucionDeCasoLimite` (`decisor_id`, `decisor_rol`, `resolucion_seleccionadas`, `resolucion_justificaciones`, `resolucion_justificacion_general`, `resuelto_en`), persistencia del nuevo orden (`posicion` y `ubicacion`) en `posicion_en_ranking` y `linea_de_corte`, bitácora inmutable de `CasoLimiteResuelto` (`CA-23.6`) con ausencia de notificaciones, rollback completo si falla la bitácora, rechazo sin rastro, y carrera concurrente (Coordinador vs. Jefatura resolviendo el mismo caso con `FOR UPDATE` sobre el ciclo, `RD-101`). Verificar el rojo antes de crear la migración.
- [x] 4.2 Configurar el mapeo owned/jsonb de `CasoLimite.Resolucion` en `EvaluacionDbContext.cs`, generar la migración `Hu23ResolucionDeCasosLimite`, verificar `EvaluacionDbContextModelSnapshot` y ejecutar en verde `CasosLimitePersistenciaTests` más todas las pruebas previas de persistencia.

## 5. API, autorización, OpenAPI y pruebas HTTP

- [x] 5.1 Escribir pruebas HTTP rojas en `Ascenso.Evaluacion.Integration.Tests` (`CasosLimiteApiTests` y `SwaggerTests`): `GET /ranking`, `GET /ranking/casos-limite/{casoLimiteId}` y `POST /ranking/casos-limite/{casoLimiteId}/resolucion` cubriendo `CA-23.1` a `CA-23.6`, `FA-1` a `FA-5`, Coordinador con `amr: otp` (`200`), Jefatura activa del comité con `amr: otp` (`200`), miembro del comité sin jefatura (`403`), Coordinador/Jefatura de otro programa (`403`/`404`), sin token (`401`), sin 2FA (`403`), Jefatura bloqueada al intentar `POST /consolidacion`, `POST /emision` o endpoints de HU-22 (`403`), y resolución seguida de `Emitir` exitoso en HU-20. Verificar el rojo.
- [x] 5.2 Añadir la política `CoordinadorOJefaturaDelComite` en `ConfiguracionDeSeguridad.cs` / `ClaimsDeAscenso.cs`, actualizar los atributos `[Authorize]` y endpoints en `RankingController.cs` (con documentación XML/Swagger completa de códigos 200/400/401/403/404/409/422) y actualizar `SwaggerTests`. Verificar en verde `CasosLimiteApiTests`, `SwaggerTests` y toda la solución.

## 6. Verificación integral en Docker real y validación final

- [x] 6.1 Levantar Docker local (PostgreSQL 16 + Keycloak 25 reales con JWT reales de Coordinador responsable con `amr: otp`, miembro designado Jefatura del comité con `amr: otp`, miembro común con `amr: otp` y Coordinador sin 2FA) junto a `Ascenso.Evaluacion.Api` real y ejecutar un recorrido E2E completo verificando `CA-23.1` a `CA-23.6`, `FA-1` a `FA-5`, inspección directa en PostgreSQL (`caso_limite`, `posicion_en_ranking`, `ranking`, `bitacora` con `CasoLimiteResuelto` sin notificaciones en `outbox` dirigidas a usuarios), y posterior `POST /ranking/emision` exitoso. Limpiar contenedores/datos temporales al terminar sin dejar secretos.
- [x] 6.2 Contrastar cobertura 1:1 de todos los escenarios de `specs/evaluacion/spec.md`, ejecutar `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln --no-restore` completo (incluyendo `ArchitectureTests` y `Integration.Tests`), ejecutar `openspec.cmd validate hu23-resolver-empates-casos-limites --strict`, `openspec.cmd status --change hu23-resolver-empates-casos-limites` y `git diff --check`. Entregar el resumen sin iniciar otra historia.

## Workflow follow-up

- Archivar el cambio con `openspec.cmd archive hu23-resolver-empates-casos-limites --yes` cuando Sergio lo indique tras completar y revisar la implementación.
- El commit, push, PR y merge los realiza Sergio.
