# Tasks — Flujo 1 del Área 2 en Frontend: Comité Evaluador, Rúbrica y Asignación (`HU-14` a `HU-16`)

## 1. CORS en `Ascenso.Evaluacion.Api` y extensión 2FA en `shared/auth/` (TDD)

- [x] 1.1 Escribir primero pruebas de integración `WebApplicationFactory` en `src/Evaluacion/tests/Ascenso.Evaluacion.Integration.Tests/` verificando peticiones preflight `OPTIONS` y `GET` con origen permitido (`http://localhost:3000`) —validando `Access-Control-Allow-Origin`, `Authorization`, `Content-Type`, `X-Correlation-Id` y cabecera expuesta `X-Correlation-Id`— y rechazo de origen no listado; confirmar fallo rojo inicial con `dotnet test`.
- [x] 1.2 Configurar la política CORS en `src/Evaluacion/Ascenso.Evaluacion.Api/Program.cs` (antes de `UseAuthentication`) y `appsettings.Development.json`, y documentar `CORS_ORIGENES_PERMITIDOS`, `NEXT_PUBLIC_EVALUACION_PROGRAMA_DEFECTO` y `NEXT_PUBLIC_EVALUACION_CICLO_DEFECTO` en `.env.example` (sin secretos); verificar que `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln` pasa en verde.
- [x] 1.3 Escribir pruebas TDD en `src/Web/src/shared/auth/__tests__/guardiaDeRuta.test.tsx` y `src/Web/src/shared/auth/__tests__/usuariosDePrueba.test.ts` cubriendo `requiereSegundoFactor` en `GuardiaDeRuta` (Coordinador sin `conSegundoFactor` ve `403` con aviso 2FA sin renderizar hijos; con `conSegundoFactor: true` renderiza hijos) y el UUID de programa semilla (`8a2c5d10-3b4e-4f61-8c70-00000000c0a1`) en usuarios de prueba del Área 2; confirmar rojo inicial con `npm --prefix src/Web test`.
- [x] 1.4 Implementar `requiereSegundoFactor?: boolean` en `src/Web/src/shared/auth/GuardiaDeRuta.tsx` y actualizar los programas de `prueba-coordinador`, `prueba-miembro` y `prueba-jefatura` en `src/Web/src/shared/auth/usuariosDePrueba.ts`; verificar las pruebas de `shared/auth/` en verde.

## 2. Contratos, adaptador HTTP del Flujo 1 y reglas puras de dominio UI (TDD)

- [x] 2.1 Crear `src/Web/src/features/evaluacion/tipos.ts` con todos los DTOs y tipos del Flujo 1 en lenguaje ubicuo exacto (`ComiteDto`, `MiembroDto`, `RespuestaDelComite`, `CandidatosAlComiteDto`, `EvaluacionPorReasignarDto`, `RubricaDto`, `CriterioDto`, `RubricaAnteriorDto`, `GuardarRubricaSolicitud`, `BandejaDeAsignacionDto`, `PostulacionEnBandejaDto`, `EvaluadoresDisponiblesDto`, `AsignarEvaluadoresSolicitud`, `AsignacionRealizadaDto`); verificar compilación con `npx tsc --noEmit`.
- [x] 2.2 Escribir pruebas TDD en `src/Web/src/features/evaluacion/api/__tests__/evaluacionApi.test.ts` y `contextoEvaluacion.test.ts` cubriendo los 12 endpoints (rutas exactas, verbos HTTP, cuerpos JSON, query `texto`, `POST /desactivacion` sin body, retorno `null` en `204` para `ciclo-anterior`, propagación de `ErrorDeApi` para `400`/`403`/`404`/`409`/`422`) y la resolución de `programaId`/`cicloId`; confirmar rojo inicial.
- [x] 2.3 Implementar `src/Web/src/features/evaluacion/api/evaluacionApi.ts` (usando `clienteHttp`) y `src/Web/src/features/evaluacion/api/contextoEvaluacion.ts`; verificar que todas las pruebas de `api/__tests__/` pasan en verde.
- [x] 2.4 Escribir pruebas TDD en `src/Web/src/features/evaluacion/utils/__tests__/validacionRubrica.test.ts` cubriendo suma exacta en centésimas (`33.33 + 33.33 + 33.34 = 100`), mensajes de suma distinta de 100 (`95%`, `0%`), más de 2 decimales, nombres vacíos o repetidos ignorando mayúsculas/espacios (`"Ensayo"` / `" ensayo "`), peso `<= 0`, rangos inválidos (`10-5`, `5-5`, `-1-10`) y umbral/puntaje mínimo fuera de `0..100`; confirmar rojo inicial.
- [x] 2.5 Implementar `src/Web/src/features/evaluacion/utils/validacionRubrica.ts` y verificar todas sus pruebas unitarias en verde.
- [x] 2.6 Escribir pruebas TDD en `src/Web/src/features/evaluacion/utils/__tests__/reglasAsignacion.test.ts` cubriendo mínimo de dos evaluaciones válidas, excepción de evaluador único con justificación válida vs. vacía/`"   "`, excepción previamente autorizada (`RD-53`), deduplicación de evaluadores (`FA-6`), fecha límite obligatoria y futura solo en la primera asignación (`RD-47`) y construcción del payload atómico por lote; confirmar rojo inicial.
- [x] 2.7 Implementar `src/Web/src/features/evaluacion/utils/reglasAsignacion.ts` y verificar todas sus pruebas unitarias en verde.

## 3. Pantalla HU-14 — Conformación del comité evaluador (TDD)

- [x] 3.1 Escribir pruebas TDD en `src/Web/src/features/evaluacion/components/__tests__/gestionComiteEvaluador.test.tsx` y `src/Web/src/app/(portal)/evaluacion/comite/__tests__/comitePage.test.tsx` cubriendo: carga inicial de comité y evaluaciones por reasignar, búsqueda de candidatos y mensaje FA-2 sin resultados, incorporación múltiple (CA-14.1) y reactivación (RD-37), advertencia no bloqueante `< 2` activos (CA-14.2), designación/reemplazo de Jefatura (CA-14.3, solo miembros activos), desactivación con `Modal` de confirmación y alerta de reasignación (CA-14.4), errores `403`/`409`/`422` y bloqueo `GuardiaDeRuta` sin rol `Coordinador` o sin `2FA` (CA-14.5); confirmar rojo inicial.
- [x] 3.2 Implementar `src/Web/src/features/evaluacion/components/GestionComiteEvaluador.tsx` y la ruta delgada `src/Web/src/app/(portal)/evaluacion/comite/page.tsx`; verificar todas las pruebas de HU-14 en verde.

## 4. Pantalla HU-15 — Rúbrica de evaluación del ciclo (TDD)

- [x] 4.1 Escribir pruebas TDD en `src/Web/src/features/evaluacion/components/__tests__/editorRubrica.test.tsx` y `src/Web/src/app/(portal)/evaluacion/rubrica/__tests__/rubricaPage.test.tsx` cubriendo: estado inicial `Borrador`, copia no destructiva del ciclo anterior (`200` sin ejecutar `PUT` y `204` sin rúbrica anterior, RD-45), validaciones en vivo de suma de pesos (`CA-15.2`) y rangos (`CA-15.3`), guardado válido a `Vigente` (`CA-15.1`), conservación de versión `Vigente` ante rechazo `422` (`RD-40`), modo solo lectura cuando `Congelada` (`CA-15.5`, `RN-06b`), error `404` por ciclo inexistente (`RD-46`) y guardia `Coordinador + 2FA` (`CA-15.6`); confirmar rojo inicial.
- [x] 4.2 Implementar `src/Web/src/features/evaluacion/components/EditorRubrica.tsx` y la ruta delgada `src/Web/src/app/(portal)/evaluacion/rubrica/page.tsx`; verificar todas las pruebas de HU-15 en verde.

## 5. Pantalla HU-16 — Bandeja de asignación de postulaciones (TDD)

- [x] 5.1 Escribir pruebas TDD en `src/Web/src/features/evaluacion/components/__tests__/bandejaAsignacion.test.tsx` y `src/Web/src/app/(portal)/evaluacion/asignaciones/__tests__/asignacionesPage.test.tsx` cubriendo: consulta de bandeja con postulaciones y fila `"Requiere reasignación"` resaltada (`CA-16.6`), bloqueos por rúbrica `Borrador` (`RD-41`) o revisión cerrada (`RD-55`), fecha límite futura obligatoria en primera asignación con aviso de congelamiento (`CA-16.5`), fecha en solo lectura en asignaciones posteriores (`RD-47`), carga de evaluadores disponibles sin conflictos (`CA-16.4`) y mensaje `FA-4` si lista vacía, excepción de evaluador único (`CA-16.2`, `CA-16.3`, `FA-2`), envío atómico del lote (`CA-16.1`, `RD-49`), preservación del lote ante `422`/`409` y guardia `Coordinador + 2FA`; confirmar rojo inicial.
- [x] 5.2 Implementar `src/Web/src/features/evaluacion/components/ModalSeleccionEvaluadores.tsx`, `src/Web/src/features/evaluacion/components/BandejaAsignacion.tsx` y la ruta delgada `src/Web/src/app/(portal)/evaluacion/asignaciones/page.tsx`; verificar todas las pruebas de HU-16 en verde.

## 6. Panel integrador `/evaluacion` y navegación secuencial del Flujo 1 (TDD)

- [x] 6.1 Escribir pruebas TDD en `src/Web/src/features/evaluacion/components/__tests__/panelEvaluacion.test.tsx` verificando: `PasoAPaso` del Flujo 1, cambio/preservación de `?programaId=&cicloId=` entre subrutas, KPIs de estado (miembros activos/mínimo, estado de rúbrica, postulaciones pendientes/por reasignar), vista diferenciada para `MiembroDelComite` sin llamadas de Coordinador y exigencia de 2FA; confirmar rojo inicial.
- [x] 6.2 Implementar `src/Web/src/features/evaluacion/components/NavegacionFlujo1.tsx`, `src/Web/src/features/evaluacion/components/PanelEvaluacion.tsx`, `src/Web/src/features/evaluacion/index.ts` y actualizar `src/Web/src/app/(portal)/evaluacion/page.tsx`; verificar todas las pruebas en verde.

## 7. Verificación integral, bitácora y validación E2E

- [x] 7.1 Verificar cobertura 1:1 de todos los escenarios del spec y ejecutar en `src/Web/`: `npm test`, `npm run lint`, `npx tsc --noEmit` y `npm run build`, confirmando código `0` sin errores ni advertencias.
- [x] 7.2 Ejecutar `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln` y verificar que todas las pruebas unitarias e integración (incluidas CORS y bitácora inmutable `MiembroAgregadoAlComite`, `MiembroDesactivadoDelComite`, `JefaturaDelComiteDesignada`, `RubricaGuardada`, `RubricaModificada`, `RubricaCongelada`, `EvaluadorAsignado`, `ExcepcionDeEvaluadorUnicoAutorizada`) pasan en verde.
- [ ] 7.3 Probar de extremo a extremo contra `Ascenso.Evaluacion.Api` (`:5002`) y `src/Web` (`npm run dev`, `:3000`) recorriendo Comité (`HU-14`) → Rúbrica (`HU-15`) → Primera Asignación (`HU-16`) y confirmando la creación de registros en la bitácora del backend y la ausencia de secretos en el repositorio.
- [x] 7.4 Validar el change completo con `openspec.cmd validate flujo1-evaluacion-comite-rubrica-asignacion --strict`.

## Workflow follow-up

- Revisar visualmente las pantallas de `/evaluacion`, `/evaluacion/comite`, `/evaluacion/rubrica` y `/evaluacion/asignaciones` levantando el frontend contra `Ascenso.Evaluacion.Api`.
- Archivar el change con `openspec.cmd archive flujo1-evaluacion-comite-rubrica-asignacion --yes` y abrir PR hacia `develop` (merge a cargo de Sergio).
