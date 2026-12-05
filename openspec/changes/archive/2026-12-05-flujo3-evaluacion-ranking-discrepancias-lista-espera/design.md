# Design — Flujo 3 del Área 2 en Frontend (`HU-20` a `HU-25`)

## Contexto y alcance

El microservicio `Ascenso.Evaluacion.Api` ya implementa íntegramente `HU-20` a `HU-25` en [`RankingController.cs`](file:///c:/Sergio/UCAB/Semestre%20Septiembre-Enero%202026/Desarrollo/Semestre/Proyecto/ASCENSO/src/Evaluacion/Ascenso.Evaluacion.Api/Controllers/RankingController.cs) y [`ListaDeEsperaController.cs`](file:///c:/Sergio/UCAB/Semestre%20Septiembre-Enero%202026/Desarrollo/Semestre/Proyecto/ASCENSO/src/Evaluacion/Ascenso.Evaluacion.Api/Controllers/ListaDeEsperaController.cs). Este change implementa las pantallas de cierre del Área 2 en `src/Web/` siguiendo la arquitectura modular (`src/app/(portal)/evaluacion/`, `src/features/evaluacion/`, `@/shared/ui`) y el lenguaje ubicuo oficial.

> **Orden de ejecución:** este change depende de que el Flujo 2 (`flujo2-evaluacion-conflicto-revision`) haya sido implementado y mergeado en `develop` antes de abrir la nueva rama para Flujo 3.

---

## 1. Mapa de rutas, roles y autorización dual

| Ruta App Router | Guardia en `page.tsx` (`GuardiaDeRuta`) | Validación adicional en componente | Componente principal |
|---|---|---|---|
| `/evaluacion/ranking` | `rolesPermitidos={["MiembroDelComite", "Coordinador"]}` y `requiereSegundoFactor` (sin `requiereJefatura` para permitir `Coordinador` sin flag de jefatura) | Si el usuario **no** tiene rol `Coordinador` y `esJefaturaDelComite !== true`, renderiza `<AccesoDenegado />` antes de llamar a la API (`CA-23.5`, `RD-99`) | `PanelRanking` |
| `/evaluacion/lista-de-espera` | `rolesPermitidos={["Coordinador"]}` y `requiereSegundoFactor` | Programa activo desde `useContextoEvaluacion` | `ConsultaListaDeEspera` |

> **Justificación del ajuste de guardia en `/evaluacion/ranking/page.tsx`:** en el placeholder original del change base se colocó `requiereJefatura` en `GuardiaDeRuta`, lo cual bloqueaba a un `Coordinador` cuya sesión tiene `esJefaturaDelComite: false` (p. ej. `prueba-coordinador`). Al implementar el Flujo 3 completo (`HU-20` + `HU-23`), `/evaluacion/ranking` debe abrirse para **`Coordinador` (con 2FA)** o **`MiembroDelComite` con `esJefaturaDelComite === true` (con 2FA)**, manteniendo bloqueado en `403` al `MiembroDelComite` con `esJefaturaDelComite: false`. `src/Web/src/app/(portal)/evaluacion/ranking/__tests__/rankingPage.test.tsx` se actualizará explícitamente para reflejar esta matriz exacta (`Coordinador` con `esJefaturaDelComite: false` → permitido; `Coordinador` sin 2FA → 403; `MiembroDelComite` con `esJefaturaDelComite: true` + 2FA → permitido; `MiembroDelComite` sin `esJefaturaDelComite` → 403).

---

## 2. Contrato HTTP exacto (9 endpoints)

| # | Método y ruta en `Ascenso.Evaluacion.Api` | Solicitud JSON | Respuesta `200` | Errores esperados |
|---|---|---|---|---|
| 1 | `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking` | — | `RankingDto` | `401`, `403`, `404` (`Ranking.NoEncontrado` o ciclo) |
| 2 | `POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/consolidacion` | sin body (`undefined`) | `RankingDto` | `400`, `401`, `403`, `404`, `409`, `422` (`Ranking.RevisionNoCerrada`, `Ranking.YaEmitido`, `Ranking.SinEvaluacionesEnviadas`, `Ranking.CondicionesNoDisponibles`) |
| 3 | `POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/emision` | `EmitirRankingSolicitud` | `RankingEmitidoDto` | `400`, `401`, `403`, `404`, `409`, `422` (`Ranking.DiscrepanciasPendientes`, `Ranking.EmpatesEnLineaDeCorte`, `Ranking.VigenciaNoFutura`, `Ranking.YaEmitido`) |
| 4 | `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/postulaciones/{postulacionId}/discrepancia` | — | `DiscrepanciaDto` | `401`, `403` (conflicto), `404` |
| 5 | `POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/postulaciones/{postulacionId}/evaluaciones-adicionales` | `EvaluacionAdicionalSolicitud` | `EvaluacionAdicionalSolicitadaDto` | `400`, `401`, `403`, `404`, `409`, `422` |
| 6 | `POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/postulaciones/{postulacionId}/confirmacion-puntaje` | `ConfirmacionDePuntajeSolicitud` | `DiscrepanciaResueltaDto` | `400`, `401`, `403`, `404`, `409`, `422` |
| 7 | `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/casos-limite/{casoLimiteId}` | — | `CasoLimiteDetalleDto` | `401`, `403` (conflicto decisor), `404` |
| 8 | `POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/casos-limite/{casoLimiteId}/resolucion` | `ResolucionDeCasoLimiteSolicitud` | `RankingDto` | `400`, `401`, `403` (conflicto decisor), `404`, `409`, `422` |
| 9 | `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/lista-de-espera` | — | `ListaDeEsperaDto` | `401`, `403`, `404` (`ListaDeEspera.NoEncontrado`) |

---

## 3. Contratos TypeScript en `src/Web/src/features/evaluacion/tipos.ts`

```ts
export type EstadoRanking = "Preliminar" | "Emitido";
export type UbicacionRespectoDelCorte = "DentroDelCorte" | "ListaDeEspera" | "BajoPuntajeMinimo";
export type TipoDeCasoLimite = "Empate" | "PresupuestoInsuficiente";
export type RolDecisor = "Coordinador" | "JefaturaDelComite";
export type FormaDeResolucion = "DecisionJustificada" | "EvaluacionAdicional";
export type EstadoListaDeEspera = "Vigente" | "Vencida" | "Cerrada";
export type EstadoDeEntradaEnListaDeEspera = "EnEspera" | "Propuesta" | "Llamada" | "Rechazada";

export interface LineaDeCorteDto {
  ultimaPosicionDentro: number;
  cupoUsado: number;
  presupuestoUsado: number;
}

export interface PosicionEnRankingDto {
  posicion: number;
  postulacionId: string;
  postulanteId: string;
  nombreDelPostulante: string;
  puntajeConsolidado: number;
  montoEstimado: number;
  discrepancia: number | null;
  discrepanciaResuelta: boolean;
  enDiscrepancia: boolean;
  ubicacion: UbicacionRespectoDelCorte;
}

export interface ResolucionDeCasoLimiteDto {
  decisorId: string;
  rol: RolDecisor;
  seleccionadas: string[];
  justificaciones: Record<string, string>;
  justificacionGeneral: string | null;
  resueltoEn: string;
}

export interface CasoLimiteDto {
  casoLimiteId: string;
  tipo: TipoDeCasoLimite;
  postulacionesInvolucradas: string[];
  cuposEnDisputa: number | null;
  presupuestoRestante: number | null;
  resuelto: boolean;
  bloqueaEmision: boolean;
  resolucion: ResolucionDeCasoLimiteDto | null;
}

export interface RankingDto {
  cicloId: string;
  estado: EstadoRanking;
  cupoDelCiclo: number;
  presupuestoDisponible: number;
  lineaDeCorte: LineaDeCorteDto;
  cupoRestante: number;
  presupuestoRestante: number;
  alerta: string | null;
  vigenciaListaDeEspera: string | null; // DateOnly "YYYY-MM-DD"
  consolidadoEn: string;
  emitidoEn: string | null;
  puedeEmitirse: boolean;
  posiciones: PosicionEnRankingDto[];
  casosLimite: CasoLimiteDto[];
}

export interface EmitirRankingSolicitud {
  vigenciaListaDeEspera: string; // "YYYY-MM-DD"
}

export interface RankingEmitidoDto {
  cicloId: string;
  ultimaPosicionDentro: number;
  cupoUsado: number;
  presupuestoUsado: number;
  seleccionadas: number;
  enListaDeEspera: number;
  rechazadasPorMinimo: number;
  vigenciaListaDeEspera: string;
  emitidoEn: string;
}

export interface NotaDeLaDiscrepanciaDto {
  criterioId: string;
  puntuacion: number | null;
  comentario: string | null;
}

export interface EvaluacionDeLaDiscrepanciaDto {
  evaluacionId: string;
  evaluadorId: string;
  nombreDelEvaluador: string;
  puntaje: number;
  notas: NotaDeLaDiscrepanciaDto[];
}

export interface MiembroElegibleDto {
  usuarioId: string;
  nombre: string;
}

export interface AccionesDeResolucionDto {
  pedirEvaluacionAdicional: boolean;
  confirmarPuntaje: boolean;
  incorporarMiembro: boolean;
}

export interface DiscrepanciaDto {
  programaId: string;
  cicloId: string;
  postulacionId: string;
  nombreDelPostulante: string;
  estadoRanking: EstadoRanking;
  puntajeConsolidado: number;
  diferencia: number | null;
  umbral: number | null;
  enDiscrepancia: boolean;
  formaDeResolucion: FormaDeResolucion | null;
  evaluaciones: EvaluacionDeLaDiscrepanciaDto[];
  evaluacionAdicionalVigenteId: string | null;
  fechaLimiteAdicionalVigente: string | null;
  miembrosElegibles: MiembroElegibleDto[];
  acciones: AccionesDeResolucionDto;
}

export interface EvaluacionAdicionalSolicitud {
  evaluadorId: string;
  fechaLimite: string; // ISO 8601 DateTimeOffset
}

export interface EvaluacionAdicionalSolicitadaDto {
  evaluacionId: string;
  postulacionId: string;
  evaluadorId: string;
  estado: EstadoEvaluacion;
  fechaLimite: string;
  asignadaEn: string;
}

export interface ConfirmacionDePuntajeSolicitud {
  justificacion: string;
}

export interface DiscrepanciaResueltaDto {
  postulacionId: string;
  forma: FormaDeResolucion;
  justificacion: string | null;
  puntajeConsolidado: number;
  diferencia: number | null;
  resueltaEn: string;
}

export interface NotaDelCasoLimiteDto {
  criterioId: string;
  puntuacion: number | null;
  comentario: string | null;
}

export interface EvaluacionDelCasoLimiteDto {
  evaluacionId: string;
  evaluadorId: string;
  nombreDelEvaluador: string;
  puntaje: number;
  notas: NotaDelCasoLimiteDto[];
}

export interface PostulacionDelCasoLimiteDto {
  postulacionId: string;
  postulanteId: string;
  nombreDelPostulante: string;
  puntajeConsolidado: number;
  montoEstimado: number;
  evaluaciones: EvaluacionDelCasoLimiteDto[];
  cabeEnPresupuestoRestante: boolean;
}

export interface CasoLimiteDetalleDto {
  programaId: string;
  cicloId: string;
  casoLimiteId: string;
  tipo: TipoDeCasoLimite;
  cuposEnDisputa: number | null;
  presupuestoRestante: number | null;
  resuelto: boolean;
  bloqueaEmision: boolean;
  involucradas: PostulacionDelCasoLimiteDto[];
  candidatasQueCaben: PostulacionDelCasoLimiteDto[];
  resolucion: ResolucionDeCasoLimiteDto | null;
}

export interface SeleccionDelCasoLimiteSolicitud {
  postulacionId: string;
  justificacion: string;
}

export interface ResolucionDeCasoLimiteSolicitud {
  seleccionadas: SeleccionDelCasoLimiteSolicitud[];
  ordenListaDeEspera: string[];
  justificacionGeneral: string | null;
}

export interface EntradaDeListaDeEsperaDto {
  postulacionId: string;
  postulanteId: string;
  nombreDelPostulante: string;
  posicion: number;
  puntajeConsolidado: number;
  montoEstimado: number;
  estado: EstadoDeEntradaEnListaDeEspera;
  propuestaEn: string | null;
  montoLiberadoPropuesta: number | null;
}

export interface ListaDeEsperaDto {
  cicloId: string;
  programaId: string;
  vigenciaHasta: string; // DateOnly "YYYY-MM-DD"
  estado: EstadoListaDeEspera;
  entradas: EntradaDeListaDeEsperaDto[];
  llamadas: EntradaDeListaDeEsperaDto[];
  rechazadas: EntradaDeListaDeEsperaDto[];
}
```

### Extensión de `ApiDeEvaluacion` en `evaluacionApi.ts`
Agregar los 9 métodos del Flujo 3:
- `obtenerRanking(programaId: string, cicloId: string): Promise<RankingDto>`
- `consolidarEvaluaciones(programaId: string, cicloId: string): Promise<RankingDto>`
- `emitirRanking(programaId: string, cicloId: string, solicitud: EmitirRankingSolicitud): Promise<RankingEmitidoDto>`
- `obtenerDiscrepancia(programaId: string, cicloId: string, postulacionId: string): Promise<DiscrepanciaDto>`
- `pedirEvaluacionAdicional(programaId: string, cicloId: string, postulacionId: string, solicitud: EvaluacionAdicionalSolicitud): Promise<EvaluacionAdicionalSolicitadaDto>`
- `confirmarPuntajeEnDiscrepancia(programaId: string, cicloId: string, postulacionId: string, solicitud: ConfirmacionDePuntajeSolicitud): Promise<DiscrepanciaResueltaDto>`
- `obtenerCasoLimite(programaId: string, cicloId: string, casoLimiteId: string): Promise<CasoLimiteDetalleDto>`
- `resolverCasoLimite(programaId: string, cicloId: string, casoLimiteId: string, solicitud: ResolucionDeCasoLimiteSolicitud): Promise<RankingDto>`
- `obtenerListaDeEspera(programaId: string, cicloId: string): Promise<ListaDeEsperaDto>`

---

## 4. Módulo de reglas puras `utils/reglasRanking.ts`

1. **`LARGO_MAXIMO_JUSTIFICACION = 1000`**, **`MENSAJE_JUSTIFICACION_FINAL_REQUERIDA = "Es obligatorio justificar la decisión final"`**, **`MOTIVO_RECHAZO_CIERRE_LISTA = "No otorgada por falta de cupo o presupuesto"`**.
2. **`esFechaDeVigenciaFutura(fechaTexto: string, hoy: Date = new Date()): boolean`:**
   - Valida formato `YYYY-MM-DD` estricto y compara contra la fecha actual UTC (`DateOnly > hoy` conforme a `VigenciaDeListaDeEspera.Crear` en C#).
3. **`validarEmisionRanking(vigenciaListaDeEspera: string, hoy?: Date)`:** retorna error claro si falta fecha o no es futura (`RD-85`).
4. **`validarEvaluacionAdicional(evaluadorId: string, fechaLimiteTexto: string, ahora?: Date)`:** exige `evaluadorId` no vacío y fecha ISO válida estrictamente futura (`> ahora`).
5. **`validarJustificacionDeDiscrepancia(justificacion: string)`:** exige `trim().length > 0` (`"Debe justificar la decisión sobre la discrepancia."`) y `trim().length <= 1000`.
6. **`validarResolucionEmpate(detalle, seleccionadasIds, justificacionesPorId, ordenNoSeleccionadas, ahora?)`:**
   - Exige `seleccionadasIds.length === detalle.cuposEnDisputa` (error exacto: `"En un empate debe seleccionar exactamente la cantidad de cupos en disputa."`).
   - Exige cada seleccionada con `trim().length > 0` (mensaje exacto: `MENSAJE_JUSTIFICACION_FINAL_REQUERIDA`) y `<= 1000`.
   - Suma `montoEstimado` de seleccionadas: si supera `detalle.presupuestoRestante`, retorna error indicando el presupuesto restante disponible (`FA-5`).
   - Valida que `ordenNoSeleccionadas` sea una permutación exacta de las involucradas no seleccionadas.
7. **`validarResolucionPresupuestoInsuficiente(detalle, dejarSinAsignar, seleccionadasIds, justificacionesPorId, justificacionGeneral, cupoRestante)`:**
   - Si `dejarSinAsignar === true`: exige `justificacionGeneral.trim().length > 0` (`MENSAJE_JUSTIFICACION_FINAL_REQUERIDA`, máx. `1000`), payload `{ seleccionadas: [], ordenListaDeEspera: [], justificacionGeneral }`.
   - Si `dejarSinAsignar === false`: exige `seleccionadasIds.length >= 1`, `seleccionadasIds.length <= cupoRestante`, suma de `montoEstimado` `<= presupuestoRestante` (`FA-5`), y cada seleccionada con justificación no vacía (`MENSAJE_JUSTIFICACION_FINAL_REQUERIDA`, máx. `1000`).
8. **`indicePrimeraFilaBajoCorte(posiciones: PosicionEnRankingDto[], ultimaPosicionDentro: number): number | null`:**
   - Retorna el `postulacionId` de la primera fila donde `posicion > ultimaPosicionDentro` cuando `ultimaPosicionDentro > 0`, para marcar `estadoDeFila` como `"corte"` en `Tabla` (dibujando la línea verde de corte justo encima de esa fila), o `"alerta"` si `enDiscrepancia === true`.

---

## 5. Diseño de componentes y flujos UI

### 5.1 `BarraContextoJefatura.tsx`
- Usada por `PanelRanking` únicamente cuando el usuario tiene `esJefaturaDelComite && !esCoordinador`.
- Ofrece selector de `programaId` (si `programas.length > 1`) y campo UUID de `cicloId` conservando `?programaId=&cicloId=` en `/evaluacion/ranking`, sin ningún enlace hacia rutas exclusivas del Coordinador (`comite`, `rubrica`, `asignaciones`, `revision`, `lista-de-espera`).

### 5.2 `PanelRanking.tsx`
- Verifica rol: si `!esCoordinador && !(esMiembroDelComite && esJefaturaDelComite)` muestra `<AccesoDenegado />`; si `!conSegundoFactor` muestra `<AccesoDenegado mensaje={MENSAJE_SIN_SEGUNDO_FACTOR} />`.
- Renderiza `NavegacionFlujo1 pasoActual={4}` para el Coordinador o `BarraContextoJefatura` para la Jefatura.
- Cuando `programa` y `ciclo` existen:
  - Llama `api.obtenerRanking(programa, ciclo)`.
  - Si responde `404` (`Ranking.NoEncontrado`):
    - Para el Coordinador: muestra estado vacío con `"Consolidar evaluaciones"` (`POST .../consolidacion`) y enlace a `/evaluacion/revision` si recibe `422` (`Ranking.RevisionNoCerrada`).
    - Para la Jefatura: muestra `EstadoVacio` informando que el Coordinador aún no consolida el ranking.
  - Si responde `200`:
    - KPIs (`TarjetaKpi`): Estado (`Preliminar` / `Emitido`), Cupo (`cupoUsado / cupoDelCiclo`, restante), Presupuesto (`formatearMoneda(presupuestoUsado)` / disponible), Discrepancias y casos límite pendientes.
    - `Alerta` si `ranking.alerta` no es nulo (`FA-5` sin cupo/presupuesto).
    - Tabla de `posiciones` (`Tabla`) con columnas: Posición (`#`), Postulante (con `Insignia` `"En evaluación"` en caso de discrepancia para reforzar `RD-90`), Puntaje consolidado (`formatearPuntaje`), Monto estimado (`formatearMoneda`), Discrepancia (`En discrepancia (diff)` / `Resuelta` / `—`), Ubicación (`Dentro del corte`, `Lista de espera`, `Bajo puntaje mínimo`), Acciones (botón `"Resolver discrepancia"` visible solo para `Coordinador` cuando `ranking.estado === "Preliminar" && fila.enDiscrepancia`).
    - Sección `"Casos límite del corte"`: tarjetas por cada `CasoLimiteDto` mostrando tipo (`Empate` o `Presupuesto insuficiente`), `cuposEnDisputa` o `presupuestoRestante`, insignia `"Resuelto"` vs `"Pendiente (bloquea emisión)"` / `"Informativo"`, y botón `"Consultar / Resolver caso"` (`ModalResolucionCasoLimite`).
    - Botonera del `Coordinador` (oculta para `Jefatura`):
      - Si `estado === "Preliminar"`: `"Recalcular consolidación"` y `"Emitir ranking definitivo"` (deshabilitado si `!ranking.puedeEmitirse`, con resumen visible de razones bloqueantes).
      - Si `estado === "Emitido"`: muestra fecha de emisión, vigencia de lista de espera y enlace directo a `/evaluacion/lista-de-espera?programaId=...&cicloId=...`.

### 5.3 `ModalEmisionRanking.tsx` (`HU-20`)
- Recibe `abierto`, `ranking`, `onCerrar`, `onConfirmar(vigencia)` y `procesando`.
- Campo `type="date"` para `vigenciaListaDeEspera` (`RD-85`: estrictamente futura respecto a hoy), vista previa de cuántas postulaciones quedarán `DentroDelCorte`, en `ListaDeEspera` y rechazadas por `BajoPuntajeMinimo`, advertencia de inmutabilidad (`CA-20.7`) y botón confirmar.

### 5.4 `ModalResolucionDiscrepancia.tsx` (`HU-22`)
- Al abrirse con `postulacionId`, llama `api.obtenerDiscrepancia(programaId, cicloId, postulacionId)`.
- Si recibe `403` (conflicto del Coordinador), muestra `Alerta tono="peligro"` sin datos de evaluaciones.
- Si recibe `200`:
  - Muestra consolidado, diferencia vs. umbral y lista en solo lectura de `evaluaciones` con sus `notas` y comentarios (`CA-22.4` / `FA-5`).
  - Si `evaluacionAdicionalVigenteId !== null`: muestra `Alerta` informando que ya existe evaluación adicional vigente hasta `fechaLimiteAdicionalVigente` e inhabilita ambos formularios (`RD-93`).
  - Opción 1 — `"Solicitar evaluación adicional"`: selector `Campo elemento="seleccion"` de `miembrosElegibles` + campo `datetime-local` de `fechaLimite` (validada futura); si `miembrosElegibles.length === 0` (`FA-3`), deshabilita la opción y muestra enlace a `/evaluacion/comite?programaId=...&cicloId=...`.
  - Opción 2 — `"Confirmar puntaje consolidado"`: `Campo elemento="area"` de justificación (`1..1000` chars), aclarando que el consolidado y evaluaciones no cambiarán y la decisión se conservará en recálculos (`DecisionJustificada`).

### 5.5 `ModalResolucionCasoLimite.tsx` (`HU-23`)
- Al abrirse con `casoLimiteId`, llama `api.obtenerCasoLimite(programaId, cicloId, casoLimiteId)`.
- Si recibe `403` (conflicto del decisor, `FA-4`), muestra `Alerta` indicando que otro rol autorizado (Coordinador o Jefatura) debe resolverlo.
- Si `detalle.resuelto === true` o `rankingEmitido === true`: muestra `detalle.resolucion` en solo lectura (`rol`, `resueltoEn`, seleccionadas, justificaciones, `justificacionGeneral`).
- Si está pendiente y editable:
  - En `Empate`: checkboxes de involucradas (conteo `seleccionadas.length / cuposEnDisputa`), textarea de justificación por cada seleccionada, resumen dinámico del monto acumulado vs. `presupuestoRestante`, y sección `"Orden de lista de espera para no seleccionadas"` con botones accesibles `"Subir"` / `"Bajar"` (`aria-label="Subir posición ..."` / `"Bajar posición ..."`).
  - En `PresupuestoInsuficiente`: radio entre `"Dejar el cupo sin asignar"` (`justificacionGeneral`) vs. `"Seleccionar postulaciones posteriores que caben"` (checkboxes sobre `candidatasQueCaben` + justificación por cada seleccionada + control de cupo/presupuesto restante).

### 5.6 `ConsultaListaDeEspera.tsx` (`/evaluacion/lista-de-espera`, `HU-24` / `HU-25`)
- Usa `NavegacionFlujo1 pasoActual={5}`.
- Llama `api.obtenerListaDeEspera(programa, ciclo)`.
- Si responde `404`: muestra `EstadoVacio` con enlace hacia `/evaluacion/ranking?programaId=...&cicloId=...`.
- Si responde `200`:
  - Cabecera con `vigenciaHasta` (`formatearFecha`), insignia de estado (`Vigente` → `"exito"`, `Vencida` → `"alerta"`, `Cerrada` → `"neutro"`), y 3 `TarjetaKpi` (En lista de espera / Propuestas, Llamadas, Rechazadas).
  - Si `estado !== "Vigente"`: `Alerta` explicando que la lista venció o cerró y no emitirá nuevas propuestas (`CA-25.4`).
  - **Tabla 1 — Entradas activas (`entradas`):** posición, postulante, puntaje consolidado, monto estimado, estado (`EnEspera` / `Propuesta`), detalle de propuesta (`propuestaEn`, `montoLiberadoPropuesta` + nota de que el otorgamiento se gestiona en Área 3 sin autoasignación).
  - **Tabla 2 — Postulaciones llamadas (`llamadas`):** trazabilidad de entradas cuya oferta ya fue emitida u otorgada (`CA-24.6`, `CA-25.3`).
  - **Tabla 3 — Rechazadas al cierre (`rechazadas`):** visible cuando `estado === "Cerrada"` o `rechazadas.length > 0`, mostrando motivo `"No otorgada por falta de cupo o presupuesto"` o `EstadoVacio` si `FA-1` cerró sin rechazadas.

---

## 6. Impacto en `NavegacionFlujo1` y pruebas del módulo

- En `NavegacionFlujo1.tsx`, completar los 6 pasos/enlaces secuenciales del Coordinador:
  1. `Panel` (`/evaluacion`)
  2. `Comité` (`/evaluacion/comite`)
  3. `Rúbrica` (`/evaluacion/rubrica`)
  4. `Asignación` (`/evaluacion/asignaciones`)
  5. `Revisión` (`/evaluacion/revision`) *(del Flujo 2)*
  6. `Ranking` (`/evaluacion/ranking`)
  7. `Lista de espera` (`/evaluacion/lista-de-espera`)
- Todas las pruebas existentes de `NavegacionFlujo1` (`aria-current`, selector de programa, aplicar ciclo) siguen funcionando sin roturas.
- Actualizar `src/Web/src/app/(portal)/evaluacion/ranking/__tests__/rankingPage.test.tsx` cuando se reemplace el placeholder para reflejar la autorización dual de Flujo 3 (`Coordinador` + 2FA y `Jefatura` + 2FA).
