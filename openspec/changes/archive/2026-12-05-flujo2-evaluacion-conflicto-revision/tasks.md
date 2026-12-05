# Tasks — Flujo 2 del Área 2 en Frontend: Conflicto, Evaluación y Cierre de Revisión (`HU-17` a `HU-19`)

> **Instrucciones de ejecución:** implementar estrictamente con **TDD (pruebas primero → fallo rojo → implementación → verde)** siguiendo el orden de las secciones en la rama `feature/flujo2-area2-frontend`. No modificar el backend (`src/Evaluacion/`).

## 1. Guardia 2FA neutral, contratos TypeScript y adaptador HTTP (TDD)

- [x] 1.1 Actualizar la constante `MENSAJE_SIN_SEGUNDO_FACTOR` en `src/Web/src/shared/auth/GuardiaDeRuta.tsx` a un texto neutral para cualquier usuario del módulo de Evaluación (conservando `"verificación en dos pasos"` y `"(2FA)"`) y verificar que `src/Web/src/shared/auth/__tests__/guardiaDeRuta.test.tsx` siga pasando en verde (añadiendo caso para `MiembroDelComite` sin `conSegundoFactor`).
- [x] 1.2 Extender `src/Web/src/features/evaluacion/tipos.ts` con todos los tipos y DTOs del Flujo 2 en lenguaje ubicuo exacto (`EstadoEvaluacion`, `EstadoDeLaDeclaracion`, `CausaDeConflicto`, `EstadoPeriodo`, `MiEvaluacionDto`, `DeclaracionDeConflictoSolicitud`, `DeclaracionRegistradaDto`, `DatoDelExpediente`, `DocumentoDelExpediente`, `ExpedienteDto`, `NotaDto`, `NotasDeMiEvaluacionDto`, `ExpedienteParaEvaluarDto`, `NotaSolicitada`, `NotasDeLaEvaluacionSolicitud`, `EvaluacionEnviadaDto`, `NotaConCriterioDto`, `EvaluacionDelComiteDto`, `PuntuacionesDelComiteDto`, `AvanceDePostulacionDto`, `AvanceDeRevisionDto`, `PeriodoCerradoDto`); verificar con `npx tsc --noEmit`.
- [x] 1.3 Ampliar primero `src/Web/src/features/evaluacion/api/__tests__/evaluacionApi.test.ts` (TDD rojo) cubriendo los **10 endpoints nuevos** (`obtenerMiBandeja`, `obtenerMiEvaluacion`, `obtenerExpedienteDeMiEvaluacion`, `declararSinConflicto` sin body, `declararConflictoDeInteres`, `guardarBorradorDeEvaluacion`, `enviarEvaluacion`, `obtenerPuntuacionesDelComite`, `obtenerAvanceDeRevision`, `cerrarPeriodoDeRevision` sin body) incluyendo propagación de `ErrorDeApi` para `403`/`404`/`409`/`422`.
- [x] 1.4 Implementar los 10 métodos en `src/Web/src/features/evaluacion/api/evaluacionApi.ts` y ampliar `apiFalsa` + fixtures de Flujo 2 en `src/Web/src/features/evaluacion/testing/apoyo.tsx`; confirmar `evaluacionApi.test.ts` en verde.

## 2. Reglas puras de validación y cálculo de puntaje (TDD)

- [x] 2.1 Escribir primero pruebas unitarias en `src/Web/src/features/evaluacion/utils/__tests__/validacionEvaluacion.test.ts` cubriendo:
  - `ETIQUETAS_CAUSA_CONFLICTO` para las 5 causas oficiales.
  - `validarDeclaracionDeConflicto`: causa vacía rechazada, explicación vacía o `"   "` rechazada (`"Debe explicar el conflicto de interés."`), más de 1000 caracteres rechazada, explicación válida aceptada para cualquier causa (`RD-59`).
  - `validarBorrador`: permite criterios sin puntuación ni comentario o solo uno de ambos (`FA-1`), rechaza puntuación fuera de `[minimo, maximo]` con mensaje exacto del rango, rechaza más de 2 decimales y comentarios `> 2000` caracteres.
  - `validarEnvioEvaluacion`: exige todos los criterios con puntuación válida y comentario no vacío (`CA-18.2`), devuelve el mensaje `"Debe puntuar y comentar todos los criterios antes de enviar"` listando incompletos, rechaza fuera de rango (`CA-18.3`).
  - `calcularPuntajeEstimado`: verifica el caso exacto `CA-18.1` (3 criterios rango `0–10`, pesos `40, 40, 20`, notas `8, 6, 10` → `76`), rangos distintos de `0` (p. ej. `1–5`), redondeo `AwayFromZero` a 2 decimales y retorno `null` cuando falta alguna nota.
  - `esEnlaceDocumentoSeguro`: acepta `https://...`, `http://...` y `/ruta`, rechaza `javascript:alert(1)`, `data:...` y `//externo`.
- [x] 2.2 Implementar `src/Web/src/features/evaluacion/utils/validacionEvaluacion.ts` y verificar todas sus pruebas en verde.

## 3. Pantallas HU-17 — Bandeja del evaluador y puerta de declaración de conflicto (TDD)

- [x] 3.1 Escribir primero pruebas en `src/Web/src/features/evaluacion/components/__tests__/bandejaDelEvaluador.test.tsx` y `src/Web/src/app/(portal)/evaluacion/mis-evaluaciones/__tests__/misEvaluacionesPage.test.tsx` cubriendo: listado multi-programa sin anuladas (`RD-60`), insignia `"Evaluación adicional"` con `fechaLimiteAdicional` (`RD-91`), filtros/KPIs de bandeja, `EstadoVacio` sin evaluaciones, enlaces a `/evaluacion/mis-evaluaciones/[evaluacionId]`, y guardia `MiembroDelComite + 2FA` (`403` si falta rol o `conSegundoFactor: false`, `/login` sin sesión).
- [x] 3.2 Implementar `src/Web/src/features/evaluacion/components/BandejaDelEvaluador.tsx` y `src/Web/src/app/(portal)/evaluacion/mis-evaluaciones/page.tsx`; verificar pruebas en verde.
- [x] 3.3 Escribir primero pruebas en `src/Web/src/features/evaluacion/components/__tests__/puertaDeclaracionConflicto.test.tsx` cubriendo: acción sin conflicto (`CA-17.2`), validación de explicación obligatoria para todas las causas (`FA-3`, `RD-59`), confirmación irreversible en `Modal` antes de llamar `declararConflictoDeInteres` (`CA-17.3`, `RD-58`), bloqueo en revisión cerrada con sugerencia de mensajería al Coordinador (`FA-5`) y modo conflicto tardío (`CA-17.4`, `FA-2`).
- [x] 3.4 Implementar `src/Web/src/features/evaluacion/components/PuertaDeclaracionConflicto.tsx`; verificar pruebas en verde.

## 4. Pantallas HU-18 — Expediente, borrador, envío y detalle de evaluación (TDD)

- [x] 4.1 Escribir primero pruebas en `src/Web/src/features/evaluacion/components/__tests__/formularioEvaluacion.test.tsx` cubriendo: renderizado de expediente y documentos con enlaces seguros, ceguera de notas ajenas (`CA-18.4`), guardado de borrador parcial (`FA-1`) mostrando `borradorGuardadoEn`, bloqueo local de envío incompleto (`CA-18.2`) o fuera de rango (`CA-18.3`), cálculo en vivo del puntaje estimado (`CA-18.1`), confirmación irreversible en `Modal` con bloqueo contra doble envío (`FA-5`), modo solo lectura cuando `Enviada` (`CA-18.5`) o `!puedeActuar` (`FA-4`), y preservación de entradas ante rechazo `422`/`409` (`FA-6`).
- [x] 4.2 Implementar `src/Web/src/features/evaluacion/components/FormularioEvaluacion.tsx`; verificar pruebas en verde.
- [x] 4.3 Escribir primero pruebas en `src/Web/src/features/evaluacion/components/__tests__/detalleDeMiEvaluacion.test.tsx` y `src/Web/src/app/(portal)/evaluacion/mis-evaluaciones/[evaluacionId]/__tests__/detalleMiEvaluacionPage.test.tsx` cubriendo:
  - Bloqueo previo estricto (`CA-17.1`): con `declaracion === "Pendiente"` muestra nombre, universidad y carrera y **no llama** a `obtenerExpedienteDeMiEvaluacion`.
  - Transición tras declarar sin conflicto (`CA-17.2`): carga expediente y muestra `FormularioEvaluacion`.
  - Declaración con conflicto previa (`CA-17.3`) o tardía sobre `EnBorrador`/`Enviada` (`CA-17.4`): oculta expediente, actualiza estado a `Anulada` y ofrece regresar a la bandeja.
  - Respuesta `404` por evaluación inexistente o ajena (`RD-56`) y guardia `MiembroDelComite + 2FA`.
- [x] 4.4 Implementar `src/Web/src/features/evaluacion/components/DetalleDeMiEvaluacion.tsx` y `src/Web/src/app/(portal)/evaluacion/mis-evaluaciones/[evaluacionId]/page.tsx`; verificar pruebas en verde.

## 5. Pantallas HU-19 — Visibilidad cruzada y seguimiento/cierre de revisión (TDD)

- [x] 5.1 Escribir primero pruebas en `src/Web/src/features/evaluacion/components/__tests__/panelPuntuacionesDelComite.test.tsx` y ampliar `detalleDeMiEvaluacion.test.tsx` cubriendo: consulta bajo demanda tras cierre en evaluación ordinaria `Enviada` (`CA-19.3`) destacando `esPropia`, ausencia total del botón y cero llamadas a `obtenerPuntuacionesDelComite` cuando `revisionCerrada === false` (`RN-08`), cuando `estado !== "Enviada"` o cuando `esAdicional === true` (`CA-22.5`), y manejo controlado de `403`/`422` (`CA-19.4`).
- [x] 5.2 Implementar `src/Web/src/features/evaluacion/components/PanelPuntuacionesDelComite.tsx` e integrarlo en `DetalleDeMiEvaluacion.tsx`; verificar pruebas en verde.
- [x] 5.3 Escribir primero pruebas en `src/Web/src/features/evaluacion/components/__tests__/seguimientoYCierreRevision.test.tsx` y `src/Web/src/app/(portal)/evaluacion/revision/__tests__/revisionPage.test.tsx` cubriendo: consulta de avance sin puntuaciones mientras `revisionCerrada === false` (`CA-19.6`, `RD-76`), alerta de fecha límite vencida con período `Abierto` (`FA-3`), deshabilitación del cierre con `"Existen N evaluaciones pendientes de envío"` (`CA-19.2`) o `Requiere reasignación` / `Sin evaluaciones asignadas` (`FA-2`, `RD-73`), cierre válido con `Modal` de confirmación (`CA-19.1`) mostrando evaluadores notificados, despliegue de evaluaciones enviadas cuando `revisionCerrada === true` (`HU-19 paso 8`), manejo `409`/`422` con recarga, y guardia `Coordinador + 2FA` (`403` para `MiembroDelComite` o sin 2FA).
- [x] 5.4 Implementar `src/Web/src/features/evaluacion/components/SeguimientoYCierreRevision.tsx` y `src/Web/src/app/(portal)/evaluacion/revision/page.tsx`; verificar pruebas en verde.

## 6. Integración en `/evaluacion`, `NavegacionFlujo1` y barrel de exportación (TDD)

- [x] 6.1 Actualizar primero `src/Web/src/features/evaluacion/components/__tests__/navegacionFlujo1.test.tsx` y `src/Web/src/features/evaluacion/components/__tests__/panelEvaluacion.test.tsx` cubriendo: inclusión del enlace/paso `"Revisión"` (`/evaluacion/revision`) preservando `?programaId=&cicloId=`, acceso real del `MiembroDelComite` con `conSegundoFactor: true` en `/evaluacion` (mostrando `BandejaDelEvaluador` o acceso directo real sin el texto `"Próximamente"`, y sin llamadas de Coordinador) y bloqueo `403` si el `MiembroDelComite` no tiene `conSegundoFactor`.
- [x] 6.2 Actualizar `src/Web/src/features/evaluacion/components/NavegacionFlujo1.tsx`, `src/Web/src/features/evaluacion/components/PanelEvaluacion.tsx` y `src/features/evaluacion/index.ts`; verificar todas las pruebas en verde.

## 7. Verificación integral de calidad, specs y E2E

- [x] 7.1 Comprobar cobertura 1:1 de cada requisito y escenario de `openspec/changes/flujo2-evaluacion-conflicto-revision/specs/web-frontend/spec.md` y ejecutar en `src/Web/`: `npm test`, `npm run lint`, `npx tsc --noEmit` y `npm run build`, confirmando código `0` sin errores ni advertencias.
- [x] 7.2 Validar el change con `openspec.cmd validate flujo2-evaluacion-conflicto-revision --strict` y verificar que ningún secreto o credencial fue agregado al repositorio (`git status` / `git diff`).
- [ ] 7.3 *(Manual / entorno local levantado)* Probar contra `Ascenso.Evaluacion.Api` (`:5002`) y `src/Web` (`:3000`) el flujo Bandeja → Declaración sin conflicto / con conflicto → Borrador y Envío (`HU-17`, `HU-18`) → Seguimiento y Cierre (`HU-19`) → Visibilidad cruzada en evaluador ordinario (y bloqueo en adicional), verificando registros `DeclaracionSinConflictoRegistrada`, `ConflictoDeInteresDeclarado`, `EvaluacionEnviada` y `PeriodoDeRevisionCerrado` en `evaluacion.bitacora`.

## Workflow follow-up

- Archivar este change con `openspec.cmd archive flujo2-evaluacion-conflicto-revision --yes` al completar la implementación y abrir el PR de `feature/flujo2-area2-frontend` → `develop` (merge a cargo de Sergio).
- Crear la nueva rama del Flujo 3 desde `develop` actualizado para implementar `openspec/changes/flujo3-evaluacion-ranking-discrepancias-lista-espera/`.
