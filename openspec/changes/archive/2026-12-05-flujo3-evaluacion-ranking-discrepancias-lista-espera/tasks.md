# Tasks — Flujo 3 del Área 2 en Frontend: Ranking, Discrepancias, Casos Límite y Lista de Espera (`HU-20` a `HU-25`)

> **Prerrequisito obligatorio:** crear una **nueva rama desde `develop`** **después** de que `feature/flujo2-area2-frontend` haya sido implementado, validado y mergeado a `develop`. Implementar estrictamente con **TDD (pruebas primero → fallo rojo → implementación → verde)**. No modificar el backend (`src/Evaluacion/`).

## 1. Contratos TypeScript, adaptador HTTP y fixtures del Flujo 3 (TDD)

- [x] 1.1 Extender `src/Web/src/features/evaluacion/tipos.ts` con todos los tipos, enums y DTOs del Flujo 3 en lenguaje ubicuo exacto (`EstadoRanking`, `UbicacionRespectoDelCorte`, `TipoDeCasoLimite`, `RolDecisor`, `FormaDeResolucion`, `EstadoListaDeEspera`, `EstadoDeEntradaEnListaDeEspera`, `LineaDeCorteDto`, `PosicionEnRankingDto`, `CasoLimiteDto`, `ResolucionDeCasoLimiteDto`, `RankingDto`, `EmitirRankingSolicitud`, `RankingEmitidoDto`, `DiscrepanciaDto`, `EvaluacionDeLaDiscrepanciaDto`, `NotaDeLaDiscrepanciaDto`, `MiembroElegibleDto`, `AccionesDeResolucionDto`, `EvaluacionAdicionalSolicitud`, `EvaluacionAdicionalSolicitadaDto`, `ConfirmacionDePuntajeSolicitud`, `DiscrepanciaResueltaDto`, `CasoLimiteDetalleDto`, `PostulacionDelCasoLimiteDto`, `EvaluacionDelCasoLimiteDto`, `NotaDelCasoLimiteDto`, `SeleccionDelCasoLimiteSolicitud`, `ResolucionDeCasoLimiteSolicitud`, `EntradaDeListaDeEsperaDto`, `ListaDeEsperaDto`); verificar con `npx tsc --noEmit`.
- [x] 1.2 Ampliar primero `src/Web/src/features/evaluacion/api/__tests__/evaluacionApi.test.ts` (TDD rojo) cubriendo los **9 endpoints nuevos** (`obtenerRanking`, `consolidarEvaluaciones` sin body, `emitirRanking`, `obtenerDiscrepancia`, `pedirEvaluacionAdicional`, `confirmarPuntajeEnDiscrepancia`, `obtenerCasoLimite`, `resolverCasoLimite`, `obtenerListaDeEspera`) y propagación de `ErrorDeApi` para `400`/`403`/`404`/`409`/`422`.
- [x] 1.3 Implementar los 9 métodos en `src/Web/src/features/evaluacion/api/evaluacionApi.ts` y ampliar `apiFalsa` + fixtures de Flujo 3 en `src/Web/src/features/evaluacion/testing/apoyo.tsx`; verificar `evaluacionApi.test.ts` en verde.

## 2. Reglas puras del ranking, discrepancias y casos límite (TDD)

- [x] 2.1 Escribir primero pruebas unitarias en `src/Web/src/features/evaluacion/utils/__tests__/reglasRanking.test.ts` cubriendo:
  - `validarEmisionRanking`: fecha vacía, fecha pasada/igual a hoy rechazada (`RD-85`) y fecha futura aceptada.
  - `validarEvaluacionAdicional`: evaluador vacío, fecha límite pasada o igual a ahora rechazada y fecha futura aceptada.
  - `validarJustificacionDeDiscrepancia`: vacía/`"   "` rechazada, `> 1000` caracteres rechazada y válida aceptada.
  - `validarResolucionEmpate`: cantidad distinta de `N` (`CA-23.2`), justificación vacía o solo espacios devuelve exactamente `"Es obligatorio justificar la decisión final"` (`FA-3`), suma de montos mayor a `presupuestoRestante` (`FA-5`), validación de permutación en `ordenListaDeEspera` y resolución válida (`CA-23.1`).
  - `validarResolucionPresupuestoInsuficiente`: dejar cupo sin asignar exige `justificacionGeneral` (`FA-1`, `"Es obligatorio justificar la decisión final"`), seleccionar posteriores exige al menos una dentro de `cupoRestante` y `presupuestoRestante` (`CA-23.4`, `FA-5`) con justificación por cada una.
  - `estadoDeFilaEnRanking` / `indicePrimeraFilaBajoCorte`: retorna `"corte"` en la primera fila tras `ultimaPosicionDentro` y `"alerta"` si `enDiscrepancia === true`.
- [x] 2.2 Implementar `src/Web/src/features/evaluacion/utils/reglasRanking.ts` y verificar todas sus pruebas en verde.

## 3. Pantallas HU-20 y HU-21 — Panel de ranking, discrepancias visuales, emisión y acceso dual (TDD)

- [x] 3.1 Escribir primero pruebas en `src/Web/src/features/evaluacion/components/__tests__/panelRanking.test.tsx`, `modalEmisionRanking.test.tsx`, `barraContextoJefatura.test.tsx` y actualizar `src/Web/src/app/(portal)/evaluacion/ranking/__tests__/rankingPage.test.tsx` cubriendo:
  - Acceso dual con 2FA: `Coordinador` (`esJefaturaDelComite: false`) accede con controles completos; `MiembroDelComite` (`esJefaturaDelComite: true`) accede en modo Jefatura acotado sin consolidar, recalcular, resolver discrepancias, emitir ni enlaces exclusivos del Coordinador (`CA-23.5`, `RD-99`); `MiembroDelComite` sin Jefatura, roles no autorizados y usuarios sin `conSegundoFactor` ven `403` sin llamar a la API.
  - Estado `404` sin consolidar: Coordinador consolida (`POST /consolidacion`) y ante `422` (`Ranking.RevisionNoCerrada`, `FA-1`) ve enlace a `/evaluacion/revision`.
  - Renderizado de posiciones (`CA-20.1` a `CA-20.4`, `CA-20.6`), línea de corte visual (`data-estado="corte"`), KPIs de cupo/presupuesto, `Alerta` sin cupo o presupuesto (`FA-5`), insignia `"En discrepancia"` solo si `enDiscrepancia === true` aclarando que sigue `En evaluación` (`CA-21.5`, `RD-90`).
  - Emisión bloqueada si `puedeEmitirse === false` (`CA-20.5`, `FA-2`, `FA-3`), habilitada cuando solo hay `PresupuestoInsuficiente`, validación de vigencia futura (`RD-85`), resumen tras emitir (`CA-20.6`) y modo inmutable cuando `estado === "Emitido"` (`CA-20.7`).
- [x] 3.2 Implementar `src/Web/src/features/evaluacion/components/BarraContextoJefatura.tsx`, `src/Web/src/features/evaluacion/components/ModalEmisionRanking.tsx`, `src/Web/src/features/evaluacion/components/PanelRanking.tsx` y actualizar `src/Web/src/app/(portal)/evaluacion/ranking/page.tsx`; verificar pruebas en verde.

## 4. Modal HU-22 — Resolución de discrepancias (TDD)

- [x] 4.1 Escribir primero pruebas en `src/Web/src/features/evaluacion/components/__tests__/modalResolucionDiscrepancia.test.tsx` e integración en `panelRanking.test.tsx` cubriendo:
  - Consulta de `DiscrepanciaDto` mostrando puntaje consolidado, diferencia, umbral y evaluaciones `Enviadas` en estricta solo lectura sin botones para editar ni excluir (`CA-22.4`, `FA-5`).
  - Solicitud de evaluación adicional con miembro elegible y fecha límite futura (`CA-22.1`, `RD-91`), bloqueo de fecha pasada/actual, e inhibición de ambas vías si `evaluacionAdicionalVigenteId !== null` (`RD-93`).
  - Escenario `FA-3` sin miembros elegibles: deshabilita solicitud adicional, muestra enlace a `/evaluacion/comite` y permite confirmar el puntaje.
  - Confirmación justificada (`CA-22.2`, `FA-1`): exige justificación no vacía (`CA-22.3`, `FA-2`, máx. 1000) y recarga el ranking al resolver.
  - Manejo de `403` (conflicto del Coordinador) y `409` (concurrencia) sin corromper la vista.
- [x] 4.2 Implementar `src/Web/src/features/evaluacion/components/ModalResolucionDiscrepancia.tsx` e integrarlo en `PanelRanking.tsx`; verificar pruebas en verde.

## 5. Modal HU-23 — Resolución de empates y casos límite por presupuesto insuficiente (TDD)

- [x] 5.1 Escribir primero pruebas en `src/Web/src/features/evaluacion/components/__tests__/modalResolucionCasoLimite.test.tsx` e integración en `panelRanking.test.tsx` cubriendo:
  - Detalle de `Empate` y `PresupuestoInsuficiente` con evaluaciones y comentarios, tanto para `Coordinador` como para `JefaturaDelComite` (`CA-23.5`).
  - Rechazo `403` por conflicto de interés del decisor (`FA-4`, `RD-100`) indicando que debe decidir el otro rol autorizado sin exponer datos.
  - Validaciones en `Empate`: exactitud de `N` cupos (`CA-23.2`), mensaje `"Es obligatorio justificar la decisión final"` (`CA-23.3`, `FA-3`), exceso de presupuesto (`FA-5`), reordenamiento `Subir`/`Bajar` de `ordenListaDeEspera` y actualización del ranking (`CA-23.1`).
  - Validaciones en `PresupuestoInsuficiente`: opción de dejar el cupo sin asignar con justificación (`FA-1`) vs. selección de `candidatasQueCaben` dentro de cupo y presupuesto (`CA-23.4`, `FA-5`).
  - Visualización en solo lectura de `resolucion` ya registrada (`CA-23.6`) y manejo `409`/`422` por concurrencia (`RD-101`).
- [x] 5.2 Implementar `src/Web/src/features/evaluacion/components/ModalResolucionCasoLimite.tsx` e integrarlo en `PanelRanking.tsx`; verificar pruebas en verde.

## 6. Pantalla HU-24 y HU-25 — Consulta de lista de espera y estado tras cierre (TDD)

- [x] 6.1 Escribir primero pruebas en `src/Web/src/features/evaluacion/components/__tests__/consultaListaDeEspera.test.tsx` y `src/Web/src/app/(portal)/evaluacion/lista-de-espera/__tests__/listaDeEsperaPage.test.tsx` cubriendo:
  - Guardia estricto `Coordinador + 2FA` (`403` para `JefaturaDelComite`, `MiembroDelComite` o sin `2FA`).
  - Lista `Vigente` (`FA-4`, `CA-24.3`, `CA-24.5`): vigencia, entradas ordenadas por `posicion`, entrada `Propuesta` con `propuestaEn` y `montoLiberadoPropuesta` aclarando gestión de oferta en Área 3 sin autoasignación.
  - Lista `Cerrada` o `Vencida` (`CA-25.1`, `CA-25.3`, `CA-25.4`, `FA-1`, `FA-2`): aviso de no emisión de nuevas propuestas, sección de `Llamadas` intactas (`CA-24.6`) y sección de `Rechazadas` con motivo `"No otorgada por falta de cupo o presupuesto"` (o `EstadoVacio` si `FA-1`).
  - Respuesta `404` sin lista conformada con enlace directo hacia `/evaluacion/ranking`.
- [x] 6.2 Implementar `src/Web/src/features/evaluacion/components/ConsultaListaDeEspera.tsx` y `src/Web/src/app/(portal)/evaluacion/lista-de-espera/page.tsx`; verificar pruebas en verde.

## 7. Integración en `NavegacionFlujo1` y barrel de exportación (TDD)

- [x] 7.1 Actualizar `src/Web/src/features/evaluacion/components/__tests__/navegacionFlujo1.test.tsx` y `NavegacionFlujo1.tsx` para incorporar las subrutas `"Ranking"` (`/evaluacion/ranking`) y `"Lista de espera"` (`/evaluacion/lista-de-espera`) preservando `?programaId=&cicloId=`, y exportar los nuevos componentes en `src/Web/src/features/evaluacion/index.ts`.

## 8. Verificación integral de calidad, specs y E2E de los 3 flujos

- [x] 8.1 Comprobar cobertura 1:1 de todos los requisitos y escenarios de `openspec/changes/flujo3-evaluacion-ranking-discrepancias-lista-espera/specs/web-frontend/spec.md` y ejecutar en `src/Web/`: `npm test`, `npm run lint`, `npx tsc --noEmit` y `npm run build` con código `0`.
- [x] 8.2 Validar el change con `openspec.cmd validate flujo3-evaluacion-ranking-discrepancias-lista-espera --strict` y verificar ausencia de secretos o credenciales (`git status` / `git diff`).
- [ ] 8.3 *(Manual / entorno local levantado)* Probar de extremo a extremo contra `Ascenso.Evaluacion.Api` (`:5002`) y `src/Web` (`:3000`) el cierre del Flujo 2 → Consolidación (`HU-20`) → Discrepancia (`HU-21`, `HU-22`) → Caso límite con Coordinador y Jefatura (`HU-23`) → Emisión y consulta de Lista de espera (`HU-24`, `HU-25`), verificando `evaluacion.bitacora` en PostgreSQL.

## Workflow follow-up

- Archivar este change con `openspec.cmd archive flujo3-evaluacion-ranking-discrepancias-lista-espera --yes` al completar la implementación y abrir el PR hacia `develop` (merge a cargo de Sergio).
