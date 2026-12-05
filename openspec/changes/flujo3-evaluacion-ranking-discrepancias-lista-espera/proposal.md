# Proposal: Flujo 3 del Área 2 en Frontend — Ranking, Discrepancias, Casos Límite y Lista de Espera (`HU-20` a `HU-25`)

## Why

El Flujo 3 completa el ciclo de evaluación y selección del Área 2 en `src/Web/` tras el cierre del período de revisión (`HU-19`):

- **Consolidación, línea de corte y emisión (`HU-20`, `HU-21`):** el `Coordinador` responsable necesita consolidar las evaluaciones `Enviadas`, visualizar el puntaje consolidado, cupo/presupuesto usado y restante, la ubicación respecto a la línea de corte (`DentroDelCorte`, `ListaDeEspera`, `BajoPuntajeMinimo`), las marcas `EnDiscrepancia` (`máx − mín > umbral`) y emitir el ranking definitivo con una fecha de vigencia futura para la lista de espera.
- **Resolución de discrepancias (`HU-22`):** antes de emitir el ranking, el `Coordinador` necesita consultar las evaluaciones `Enviadas` (en estricta solo lectura, sin modificarlas ni excluirlas) y resolver cada discrepancia ya sea solicitando una evaluación adicional con fecha límite propia a un miembro elegible o confirmando el puntaje consolidado con una justificación obligatoria (`DecisionJustificada`).
- **Resolución de casos límite (`HU-23`):** tanto el `Coordinador` responsable como el miembro activo designado como **Jefatura del comité** (`esJefaturaDelComite === true`, que **no** es un rol de Keycloak sino una capacidad) deben poder consultar `/evaluacion/ranking` con 2FA, resolver empates en la línea de corte seleccionando exactamente `N` postulaciones con justificación individual y orden explícito de lista de espera, y resolver casos de presupuesto insuficiente dejando el cupo sin asignar o eligiendo postulaciones posteriores que quepan.
- **Lista de espera y cierre (`HU-24`, `HU-25`):** el `Coordinador` necesita consultar la lista de espera conformada tras la emisión, ver postulaciones `EnEspera`, `Propuesta` (cuando se libera cupo/presupuesto desde Área 3/4), `Llamada` (preservadas para trazabilidad) y `Rechazada` tras el cierre automático al vencer `vigenciaHasta`.

Actualmente `/evaluacion/ranking` es solo un placeholder creado en el change base, y no existe pantalla para `/evaluacion/lista-de-espera`. El microservicio `Ascenso.Evaluacion.Api` ya expone todos los **9 endpoints** en `RankingController` (8) y `ListaDeEsperaController` (1) con CORS, JWT, `amr: otp` y alcance por programa.

> **Secuencia de ramas:** este change debe implementarse en una rama nueva creada desde `develop` **después** de implementar, validar y mergear el Flujo 2 (`flujo2-evaluacion-conflicto-revision`).

## What Changes

### 1. Contratos, adaptador HTTP y reglas puras en `src/Web/src/features/evaluacion/`
- **`tipos.ts`:** agregar los tipos y DTOs del Flujo 3 en lenguaje ubicuo exacto (`EstadoRanking`, `UbicacionRespectoDelCorte`, `TipoDeCasoLimite`, `RolDecisor`, `FormaDeResolucion`, `EstadoListaDeEspera`, `EstadoDeEntradaEnListaDeEspera`, `RankingDto`, `PosicionEnRankingDto`, `CasoLimiteDto`, `LineaDeCorteDto`, `RankingEmitidoDto`, `DiscrepanciaDto`, `EvaluacionDeLaDiscrepanciaDto`, `MiembroElegibleDto`, `AccionesDeResolucionDto`, `EvaluacionAdicionalSolicitadaDto`, `DiscrepanciaResueltaDto`, `CasoLimiteDetalleDto`, `PostulacionDelCasoLimiteDto`, `ResolucionDeCasoLimiteDto`, `ListaDeEsperaDto`, `EntradaDeListaDeEsperaDto`, y los cuerpos de solicitud).
- **`api/evaluacionApi.ts`:** extender `ApiDeEvaluacion` y `crearEvaluacionApi` con los **9 endpoints** del Flujo 3.
- **`utils/reglasRanking.ts`:** utilidades puras para validar fecha futura de vigencia (`DateOnly > hoy`), fecha límite futura de evaluación adicional, justificaciones (`1..1000` caracteres, devolviendo `"Es obligatorio justificar la decisión final"` en `HU-23`), validación de selección en `Empate` (`seleccionadas.length === cuposEnDisputa`, presupuesto restante y permutación exacta de `ordenListaDeEspera`) y `PresupuestoInsuficiente` (sin asignar con justificación general vs. posteriores que caben), además de localizar la fila del separador de corte en `Tabla`.
- **`testing/apoyo.tsx`:** ampliar `apiFalsa` y agregar fixtures del Flujo 3 conservando la compatibilidad con Flujos 1 y 2.

### 2. Pantallas y componentes del Flujo 3 en `src/Web/`
- **`/evaluacion/ranking/page.tsx` (`Coordinador` | `MiembroDelComite` + `requiereSegundoFactor`):**
  - Reemplazar el placeholder actual exigiendo `requiereSegundoFactor` y manteniendo acceso dual (`Coordinador` con 2FA **o** `MiembroDelComite` con `esJefaturaDelComite: true` y 2FA, bloqueando a `MiembroDelComite` sin Jefatura en `PanelRanking` con `403 AccesoDenegado`).
  - Renderizar `PanelRanking` (`HU-20` a `HU-23`), que coordina:
    - **`BarraContextoJefatura`** cuando el usuario es Jefatura sin rol `Coordinador` (permite cambiar programa/ciclo sin exponer enlaces de Comité/Rúbrica/Asignación/Revisión/Lista de espera).
    - **`ModalEmisionRanking` (`HU-20`):** fecha de vigencia futura, advertencia de inmutabilidad y rechazo de `BajoPuntajeMinimo`, resumen tras emitir.
    - **`ModalResolucionDiscrepancia` (`HU-22`):** evaluaciones `Enviadas` en solo lectura, solicitud de evaluación adicional o confirmación justificada (`DecisionJustificada`), aviso cuando no hay miembros elegibles (`FA-3` + enlace a `/evaluacion/comite`), bloqueo mutuo si hay adicional vigente (`RD-93`), y manejo de conflicto (`403`) o concurrencia (`409`).
    - **`ModalResolucionCasoLimite` (`HU-23`):** detalle de involucradas y evaluaciones con comentarios, resolución de `Empate` (con reordenamiento accesible `Subir`/`Bajar` para lista de espera) o `PresupuestoInsuficiente` (`candidatasQueCaben` vs. cupo sin asignar), control de presupuesto restante, modo solo lectura cuando ya fue resuelto o el ranking está `Emitido`, y aviso `403` por conflicto de interés del decisor (`FA-4`).
- **`/evaluacion/lista-de-espera/page.tsx` (`Coordinador` + `requiereSegundoFactor`):**
  - Renderizar `ConsultaListaDeEspera` (`HU-24`, `HU-25`), mostrando estado (`Vigente`, `Vencida`, `Cerrada`), `vigenciaHasta`, entradas activas (`EnEspera` y `Propuesta` con `propuestaEn` / `montoLiberadoPropuesta` aclarando que la oferta se gestiona en Área 3), entradas `Llamadas` preservadas y entradas `Rechazadas` tras el cierre por vencimiento.
- **`NavegacionFlujo1.tsx` y `PanelEvaluacion.tsx`:** agregar subrutas `"Ranking"` (`/evaluacion/ranking`) y `"Lista de espera"` (`/evaluacion/lista-de-espera`) en la barra de navegación del módulo de Evaluación conservando `?programaId=&cicloId=`.

## Capabilities

### New Capabilities
- *(Ninguna capability nueva; todos los requisitos amplían `web-frontend`.)*

### Modified Capabilities
- `web-frontend`: agrega las pantallas, adaptadores HTTP, validaciones y controles de acceso dual (`Coordinador` / `JefaturaDelComite` + 2FA) para el Flujo 3 del Área 2 (`HU-20` a `HU-25`).

## Impact

- **Archivos nuevos en `src/Web/`:**
  - `src/app/(portal)/evaluacion/lista-de-espera/page.tsx` y `__tests__/listaDeEsperaPage.test.tsx`
  - `src/features/evaluacion/utils/reglasRanking.ts` y `__tests__/reglasRanking.test.ts`
  - `src/features/evaluacion/components/BarraContextoJefatura.tsx`, `PanelRanking.tsx`, `ModalEmisionRanking.tsx`, `ModalResolucionDiscrepancia.tsx`, `ModalResolucionCasoLimite.tsx`, `ConsultaListaDeEspera.tsx` y sus pruebas unitarias en `components/__tests__/`.
- **Archivos modificados en `src/Web/`:**
  - `src/app/(portal)/evaluacion/ranking/page.tsx` y actualización de `__tests__/rankingPage.test.tsx`
  - `src/features/evaluacion/{tipos.ts,index.ts}`
  - `src/features/evaluacion/api/evaluacionApi.ts`
  - `src/features/evaluacion/components/{NavegacionFlujo1.tsx,PanelEvaluacion.tsx}`
  - `src/features/evaluacion/testing/apoyo.tsx`
- **Sin cambios en backend:** `src/Evaluacion/` no requiere modificaciones.
- **Sin cambios en `shared/auth/navegacionPorRol.ts`:** el menú lateral conserva intactas sus entradas actuales (`Evaluación`, `Mis evaluaciones` y `Ranking y casos límite` para Jefatura), mientras el Coordinador accede a Ranking y Lista de espera desde la barra del módulo `/evaluacion` (manteniendo intacto `navegacionPorRol.test.ts`).
