# Proposal: Flujo 2 del Área 2 en Frontend — Declaración de Conflicto, Evaluación y Cierre de Revisión (`HU-17` a `HU-19`)

## Why

El Flujo 1 del Área 2 (`/evaluacion`, `/evaluacion/comite`, `/evaluacion/rubrica`, `/evaluacion/asignaciones`) ya está implementado y consolidado en `openspec/specs/web-frontend/spec.md`, pero el trabajo real del evaluador y el cierre del período de revisión siguen pendientes en `src/Web/`:

- El `MiembroDelComite` autenticado con verificación en dos pasos (`2FA`) aún ve en `/evaluacion` el aviso provisional *"Próximamente disponible en el Flujo 2 de Evaluación"* y no tiene pantallas para atender sus postulaciones asignadas (`HU-17`, `HU-18`), declarar conflicto de interés antes de abrir el expediente (`RN-02`), guardar borradores, enviar su evaluación ni consultar las puntuaciones cruzadas al cerrarse el período (`HU-19`, `RN-08`). Tampoco puede atender evaluaciones adicionales solicitadas desde `HU-22`.
- El `Coordinador` responsable aún no cuenta con pantalla para monitorear el avance de revisión del ciclo sin ver puntuaciones ni cerrar definitivamente el período de revisión (`HU-19`), paso obligatorio previo a la consolidación del ranking (`HU-20`).

El microservicio `Ascenso.Evaluacion.Api` ya expone en producción/desarrollo todos los endpoints de `MisEvaluacionesController` (8 endpoints) y `RevisionController` (2 endpoints) con JWT, alcance por programa, `amr: otp`, ceguera entre evaluadores y CORS habilitado.

## What Changes

### 1. Contratos, adaptador HTTP y reglas puras en `src/Web/src/features/evaluacion/`
- **`tipos.ts`:** incorporar los DTOs, tipos de solicitud y literales de estado/causa 1:1 con `MisEvaluacionesController`, `RevisionController` y los DTOs C# (`MiEvaluacionDto`, `DeclaracionRegistradaDto`, `ExpedienteParaEvaluarDto`, `NotasDeMiEvaluacionDto`, `EvaluacionEnviadaDto`, `PuntuacionesDelComiteDto`, `AvanceDeRevisionDto`, `AvanceDePostulacionDto`, `PeriodoCerradoDto`, `CausaDeConflicto`, `EstadoEvaluacion`, `EstadoDeLaDeclaracion`, `EstadoPeriodo`).
- **`api/evaluacionApi.ts`:** extender `ApiDeEvaluacion` y `crearEvaluacionApi` con los **10 endpoints** del Flujo 2 usando `clienteHttp` (JWT + `X-Correlation-Id`).
- **`utils/validacionEvaluacion.ts`:** implementar utilidades puras para validar declaración de conflicto (`CausaDeConflicto` + explicación obligatoria `1..1000`), validar borrador (`[minimo, maximo]`, hasta 2 decimales, comentario `<= 2000`), validar envío completo (todos los criterios puntuados y comentados), calcular el puntaje estimado con la fórmula exacta del dominio (`Rubrica.CalcularPuntaje` redondeado a 2 decimales `AwayFromZero`) y verificar enlaces seguros de documentos del expediente.
- **`testing/apoyo.tsx`:** extender `apiFalsa` y fixtures de prueba para cubrir todo el Flujo 2 sin romper las pruebas existentes del Flujo 1.

### 2. Pantallas y componentes del Flujo 2 en `src/Web/`
- **`/evaluacion/mis-evaluaciones/page.tsx` (`MiembroDelComite` + `requiereSegundoFactor`):** renderiza `BandejaDelEvaluador` con todas sus evaluaciones no anuladas en los programas que integra, distinguiendo evaluaciones ordinarias de evaluaciones adicionales (`esAdicional`, `fechaLimiteAdicional`, `puedeActuar`).
- **`/evaluacion/mis-evaluaciones/[evaluacionId]/page.tsx` (`MiembroDelComite` + `requiereSegundoFactor`):** renderiza `DetalleDeMiEvaluacion`, que orquesta:
  - **`PuertaDeclaracionConflicto` (`HU-17`):** mientras `declaracion === "Pendiente"` (`puedeVerExpediente === false`), muestra solo nombre del postulante, universidad, carrera, estado y fecha límite sin solicitar el expediente; permite declarar sin conflicto o declarar conflicto (con causa, explicación obligatoria y `Modal` de confirmación irreversible).
  - **`FormularioEvaluacion` (`HU-18`):** tras declarar sin conflicto, carga `GET /expediente`, muestra datos y documentos del postulante, la rúbrica del ciclo y únicamente las notas propias (`CA-18.4`), permite guardar borrador parcial (`PUT /borrador`), muestra puntaje estimado en vivo, confirma envío definitivo (`POST /envio`) con protección contra doble clic, soporta conflicto tardío (`HU-17 FA-2`) y bloquea edición cuando la evaluación está `Enviada`, la revisión cerró o la evaluación adicional venció.
  - **`PanelPuntuacionesDelComite` (`HU-19`):** habilitado únicamente para evaluadores ordinarios (`esAdicional === false`) cuya evaluación esté `Enviada` y con `revisionCerrada === true` (`CA-19.3`, `CA-22.5`).
- **`/evaluacion/revision/page.tsx` (`Coordinador` + `requiereSegundoFactor`):** renderiza `SeguimientoYCierreRevision` (`HU-19`), con KPIs del período, tabla de avance por postulación (`Asignadas`, `EnBorrador`, `Enviadas`, `Anuladas`, mínimo, evaluadores pendientes, marcas `Requiere reasignación` / `Sin evaluaciones asignadas`), cierre definitivo del período con `Modal` de confirmación irreversible y visualización de evaluaciones enviadas tras el cierre.
- **`PanelEvaluacion.tsx`, `NavegacionFlujo1.tsx` y `GuardiaDeRuta.tsx`:**
  - Reemplazar el aviso *"Próximamente"* en `EntradaDelMiembro` de `PanelEvaluacion.tsx` por la entrada real de `MiembroDelComite` con 2FA hacia/con `BandejaDelEvaluador` (manteniendo acceso denegado `403` si falta `2FA` o si el rol no corresponde).
  - Agregar el paso/subruta `"Revisión"` (`/evaluacion/revision`) en `NavegacionFlujo1.tsx` preservando `?programaId=&cicloId=` y manteniendo retrocompatibilidad de pruebas del Flujo 1.
  - Hacer neutral `MENSAJE_SIN_SEGUNDO_FACTOR` en `GuardiaDeRuta.tsx` para aplicar por igual a `Coordinador` y `MiembroDelComite` (conservando el texto clave `"verificación en dos pasos"`).

## Capabilities

### New Capabilities
- *(Ninguna capability nueva; todos los requisitos amplían `web-frontend`.)*

### Modified Capabilities
- `web-frontend`: añade las pantallas, adaptadores HTTP, validaciones locales y controles de acceso 2FA para el Flujo 2 del Área 2 (`HU-17`, `HU-18` y `HU-19`).

## Impact

- **Archivos nuevos en `src/Web/`:**
  - `src/app/(portal)/evaluacion/mis-evaluaciones/page.tsx` y `__tests__/misEvaluacionesPage.test.tsx`
  - `src/app/(portal)/evaluacion/mis-evaluaciones/[evaluacionId]/page.tsx` y `__tests__/detalleMiEvaluacionPage.test.tsx`
  - `src/app/(portal)/evaluacion/revision/page.tsx` y `__tests__/revisionPage.test.tsx`
  - `src/features/evaluacion/utils/validacionEvaluacion.ts` y `__tests__/validacionEvaluacion.test.ts`
  - `src/features/evaluacion/components/BandejaDelEvaluador.tsx`, `PuertaDeclaracionConflicto.tsx`, `FormularioEvaluacion.tsx`, `PanelPuntuacionesDelComite.tsx`, `DetalleDeMiEvaluacion.tsx`, `SeguimientoYCierreRevision.tsx` y sus pruebas unitarias en `components/__tests__/`.
- **Archivos modificados en `src/Web/`:** `shared/auth/GuardiaDeRuta.tsx`, `features/evaluacion/{tipos.ts,index.ts}`, `features/evaluacion/api/evaluacionApi.ts`, `features/evaluacion/components/{NavegacionFlujo1.tsx,PanelEvaluacion.tsx}`, `features/evaluacion/testing/apoyo.tsx` y pruebas asociadas.
- **Sin cambios en backend:** `src/Evaluacion/` no requiere cambios ni migraciones adicionales.
- **Prerrequisito de rama:** se implementa con TDD estricto en la rama `feature/flujo2-area2-frontend` y se verifica con Vitest, ESLint, `tsc --noEmit` y `next build --webpack`.
