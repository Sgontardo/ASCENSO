# Design — Flujo 2 del Área 2 en Frontend (`HU-17`, `HU-18`, `HU-19`)

## Contexto y alcance

El microservicio `Ascenso.Evaluacion.Api` ya implementa completamente los flujos `HU-17`, `HU-18` y `HU-19` en [`MisEvaluacionesController.cs`](file:///c:/Sergio/UCAB/Semestre%20Septiembre-Enero%202026/Desarrollo/Semestre/Proyecto/ASCENSO/src/Evaluacion/Ascenso.Evaluacion.Api/Controllers/MisEvaluacionesController.cs) y [`RevisionController.cs`](file:///c:/Sergio/UCAB/Semestre%20Septiembre-Enero%202026/Desarrollo/Semestre/Proyecto/ASCENSO/src/Evaluacion/Ascenso.Evaluacion.Api/Controllers/RevisionController.cs). Este change implementa su consumo completo en `src/Web/` respetando la arquitectura modular (`src/app/(portal)/evaluacion/` + `src/features/evaluacion/` + `src/shared/`), los tokens del Design System (`@/shared/ui`) y el lenguaje ubicuo oficial.

---

## 1. Mapa de rutas, roles y guardias

| Ruta App Router | Roles permitidos (`GuardiaDeRuta`) | 2FA (`requiereSegundoFactor`) | Componente principal |
|---|---|---|---|
| `/evaluacion` | `Coordinador` \| `MiembroDelComite` (en `PanelEvaluacion`) | `true` | `PanelEvaluacion` (panel Flujo 1 para Coordinador; entrada real de `BandejaDelEvaluador` para `MiembroDelComite`) |
| `/evaluacion/mis-evaluaciones` | `["MiembroDelComite"]` | `true` | `BandejaDelEvaluador` (`HU-17`) |
| `/evaluacion/mis-evaluaciones/[evaluacionId]` | `["MiembroDelComite"]` | `true` | `DetalleDeMiEvaluacion` (`HU-17`, `HU-18`, `HU-19` cruce) |
| `/evaluacion/revision` | `["Coordinador"]` | `true` | `SeguimientoYCierreRevision` (`HU-19`) |

> **Nota sobre `GuardiaDeRuta.tsx`:** actualizar `MENSAJE_SIN_SEGUNDO_FACTOR` de *"para el Coordinador responsable"* a *"para operar en el módulo de Evaluación"* manteniendo las frases `"verificación en dos pasos"` y `"(2FA)"` para que tanto evaluadores como coordinadores reciban un mensaje exacto y ninguna prueba existente (`guardiaDeRuta.test.tsx`, `panelEvaluacion.test.tsx`, `comitePage.test.tsx`, `rubricaPage.test.tsx`, `asignacionesPage.test.tsx`) falle.

---

## 2. Contrato HTTP exacto (10 endpoints)

| # | Método y ruta en `Ascenso.Evaluacion.Api` | Solicitud JSON | Respuesta `200` | Errores esperados |
|---|---|---|---|---|
| 1 | `GET /api/evaluacion/mis-evaluaciones` | — | `MiEvaluacionDto[]` | `401`, `403` |
| 2 | `GET /api/evaluacion/mis-evaluaciones/{evaluacionId}` | — | `MiEvaluacionDto` | `401`, `403`, `404` |
| 3 | `GET /api/evaluacion/mis-evaluaciones/{evaluacionId}/expediente` | — | `ExpedienteParaEvaluarDto` | `401`, `403`, `404`, `422` (`Evaluacion.DeclaracionPendiente`, `Evaluacion.Anulada`) |
| 4 | `POST /api/evaluacion/mis-evaluaciones/{evaluacionId}/declaracion-sin-conflicto` | sin body (`undefined`) | `DeclaracionRegistradaDto` | `401`, `403`, `404`, `409`, `422` (`Evaluacion.Anulada`, `Evaluacion.RevisionCerrada`, `Evaluacion.AdicionalVencida`) |
| 5 | `POST /api/evaluacion/mis-evaluaciones/{evaluacionId}/declaracion-de-conflicto` | `DeclaracionDeConflictoSolicitud` | `DeclaracionRegistradaDto` | `400`, `401`, `403`, `404`, `409`, `422` |
| 6 | `PUT /api/evaluacion/mis-evaluaciones/{evaluacionId}/borrador` | `NotasDeLaEvaluacionSolicitud` | `NotasDeMiEvaluacionDto` | `400`, `401`, `403`, `404`, `409`, `422` |
| 7 | `POST /api/evaluacion/mis-evaluaciones/{evaluacionId}/envio` | `NotasDeLaEvaluacionSolicitud` | `EvaluacionEnviadaDto` | `400`, `401`, `403`, `404`, `409`, `422` |
| 8 | `GET /api/evaluacion/mis-evaluaciones/{evaluacionId}/puntuaciones-del-comite` | — | `PuntuacionesDelComiteDto` | `401`, `403`, `404`, `422` (`Evaluacion.RevisionAbierta`) |
| 9 | `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/revision` | — | `AvanceDeRevisionDto` | `401`, `403`, `404` |
| 10 | `POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/revision/cierre` | sin body (`undefined`) | `PeriodoCerradoDto` | `400`, `401`, `403`, `404`, `409`, `422` (`Ciclo.EvaluacionesPendientes`, `Ciclo.PostulacionesBajoMinimo`) |

> Todos los endpoints retornan `ProblemDetails` en errores y son adaptados a `ErrorDeApi` automáticamente por `clienteHttp`. En `Post .../declaracion-sin-conflicto` y `Post .../revision/cierre` enviar `undefined` como segundo argumento de `cliente.enviarPost` (idéntico a `desactivarMiembro` en Flujo 1).

---

## 3. Contratos TypeScript en `src/Web/src/features/evaluacion/tipos.ts`

Los nombres de propiedades reflejan 1:1 la serialización camelCase de `System.Text.Json`:

```ts
export type EstadoEvaluacion = "Asignada" | "EnBorrador" | "Enviada" | "Anulada";
export type EstadoDeLaDeclaracion = "Pendiente" | "SinConflicto" | "ConConflicto";
export type CausaDeConflicto =
  | "Parentesco"
  | "RelacionAcademica"
  | "RelacionLaboral"
  | "RelacionPersonal"
  | "Otra";
export type EstadoPeriodo = "NoIniciado" | "Abierto" | "Cerrado";

export interface MiEvaluacionDto {
  evaluacionId: string;
  programaId: string;
  cicloId: string;
  postulacionId: string;
  nombreDelPostulante: string;
  universidad: string;
  carrera: string;
  estado: EstadoEvaluacion;
  declaracion: EstadoDeLaDeclaracion;
  declaradaEn: string | null;
  fechaLimiteDeRevision: string | null;
  revisionCerrada: boolean;
  puedeVerExpediente: boolean;
  esAdicional: boolean;
  fechaLimiteAdicional: string | null;
  puedeActuar: boolean;
}

export interface DeclaracionDeConflictoSolicitud {
  causa: CausaDeConflicto;
  explicacion: string;
}

export interface DeclaracionRegistradaDto {
  evaluacionId: string;
  estado: EstadoEvaluacion;
  declaracion: EstadoDeLaDeclaracion;
  declaradaEn: string | null;
  puedeVerExpediente: boolean;
}

export interface DatoDelExpediente {
  nombre: string;
  valor: string;
}

export interface DocumentoDelExpediente {
  nombre: string;
  tipo: string;
  enlace: string;
}

export interface ExpedienteDto {
  postulacionId: string;
  datos: DatoDelExpediente[];
  documentos: DocumentoDelExpediente[];
}

export interface NotaDto {
  criterioId: string;
  puntuacion: number | null;
  comentario: string | null;
}

export interface NotasDeMiEvaluacionDto {
  evaluacionId: string;
  estado: EstadoEvaluacion;
  notas: NotaDto[];
  puntaje: number | null;
  borradorGuardadoEn: string | null;
  enviadaEn: string | null;
}

export interface ExpedienteParaEvaluarDto {
  evaluacionId: string;
  expediente: ExpedienteDto;
  rubrica: RubricaDto | null;
  miEvaluacion: NotasDeMiEvaluacionDto | null;
}

export interface NotaSolicitada {
  criterioId: string;
  puntuacion: number | null;
  comentario: string | null;
}

export interface NotasDeLaEvaluacionSolicitud {
  notas: NotaSolicitada[];
}

export interface EvaluacionEnviadaDto {
  evaluacionId: string;
  estado: EstadoEvaluacion;
  puntaje: number;
  enviadaEn: string;
}

export interface NotaConCriterioDto {
  criterio: string;
  puntuacion: number | null;
  comentario: string | null;
}

export interface EvaluacionDelComiteDto {
  evaluador: string;
  puntaje: number | null;
  notas: NotaConCriterioDto[];
  esPropia: boolean;
}

export interface PuntuacionesDelComiteDto {
  evaluacionId: string;
  postulacionId: string;
  evaluaciones: EvaluacionDelComiteDto[];
}

export interface AvanceDePostulacionDto {
  postulacionId: string;
  nombreDelPostulante: string;
  asignadas: number;
  enBorrador: number;
  enviadas: number;
  anuladas: number;
  minimo: number;
  requiereReasignacion: boolean;
  sinEvaluaciones: boolean;
  evaluadoresPendientes: string[];
  evaluaciones: EvaluacionDelComiteDto[] | null;
}

export interface AvanceDeRevisionDto {
  cicloId: string;
  estadoPeriodo: EstadoPeriodo;
  fechaLimiteDeRevision: string | null;
  revisionCerrada: boolean;
  pendientes: number;
  puedeCerrarse: boolean;
  postulaciones: AvanceDePostulacionDto[];
}

export interface PeriodoCerradoDto {
  cicloId: string;
  cerradoEn: string;
  evaluadoresNotificados: number;
}
```

### Extensión de `ApiDeEvaluacion` en `evaluacionApi.ts`
Agregar los 10 métodos manteniendo intactos los 12 del Flujo 1:
- `obtenerMiBandeja(): Promise<MiEvaluacionDto[]>`
- `obtenerMiEvaluacion(evaluacionId: string): Promise<MiEvaluacionDto>`
- `obtenerExpedienteDeMiEvaluacion(evaluacionId: string): Promise<ExpedienteParaEvaluarDto>`
- `declararSinConflicto(evaluacionId: string): Promise<DeclaracionRegistradaDto>`
- `declararConflictoDeInteres(evaluacionId: string, solicitud: DeclaracionDeConflictoSolicitud): Promise<DeclaracionRegistradaDto>`
- `guardarBorradorDeEvaluacion(evaluacionId: string, solicitud: NotasDeLaEvaluacionSolicitud): Promise<NotasDeMiEvaluacionDto>`
- `enviarEvaluacion(evaluacionId: string, solicitud: NotasDeLaEvaluacionSolicitud): Promise<EvaluacionEnviadaDto>`
- `obtenerPuntuacionesDelComite(evaluacionId: string): Promise<PuntuacionesDelComiteDto>`
- `obtenerAvanceDeRevision(programaId: string, cicloId: string): Promise<AvanceDeRevisionDto>`
- `cerrarPeriodoDeRevision(programaId: string, cicloId: string): Promise<PeriodoCerradoDto>`

---

## 4. Módulo de reglas puras `utils/validacionEvaluacion.ts`

1. **`ETIQUETAS_CAUSA_CONFLICTO: Record<CausaDeConflicto, string>`:**
   - `Parentesco`: `"Parentesco"`
   - `RelacionAcademica`: `"Relación académica"`
   - `RelacionLaboral`: `"Relación laboral"`
   - `RelacionPersonal`: `"Relación personal"`
   - `Otra`: `"Otra"`
2. **`LARGO_MAXIMO_EXPLICACION = 1000`**, **`LARGO_MAXIMO_COMENTARIO = 2000`**.
3. **`validarDeclaracionDeConflicto(causa: CausaDeConflicto | "", explicacion: string)`:**
   - Verifica que `causa` pertenezca a `ETIQUETAS_CAUSA_CONFLICTO`.
   - Verifica `explicacion.trim().length > 0` (si falla: `"Debe explicar el conflicto de interés."`) y `explicacion.trim().length <= 1000`.
4. **Tipo de estado de formulario por criterio (`NotaEnFormulario`):**
   `{ puntuacionTexto: string; comentario: string }` (permite conservar lo digitado aunque aún sea parcial o inválido al escribir).
5. **`validarBorrador(criterios: CriterioDto[], notasPorCriterio: Record<string, NotaEnFormulario>)`:**
   - Si `puntuacionTexto.trim() !== ""`:
     - Debe parsear como número finito con hasta 2 decimales (`tieneHastaDosDecimales` reutilizable de `validacionRubrica.ts` o helper local compartido).
     - Debe cumplir `valor >= criterio.minimo && valor <= criterio.maximo` (error exacto: `` `La puntuación de «${criterio.nombre}» debe estar entre ${criterio.minimo} y ${criterio.maximo}.` ``).
   - Si `comentario.length > 2000`: error `"El comentario no puede superar 2000 caracteres."`.
   - Construye `notas: NotaSolicitada[]` (incluyendo criterios con puntuación válida y/o comentario no vacío; omite o envía `null` en campos en blanco conforme a `NotaSolicitada`).
6. **`validarEnvioEvaluacion(criterios: CriterioDto[], notasPorCriterio: Record<string, NotaEnFormulario>)`:**
   - Exige que todos los criterios tengan puntuación no vacía válida (`[minimo, maximo]`, `<= 2` decimales) **y** comentario con `trim().length > 0` (`<= 2000`).
   - Si faltan criterios por puntuar o comentar, retorna error general exacto: `` `Debe puntuar y comentar todos los criterios antes de enviar. Criterios incompletos: ${incompletos.join(", ")}.` `` además de `erroresPorCriterio`.
7. **`calcularPuntajeEstimado(criterios: CriterioDto[], notasPorCriterio: Record<string, NotaEnFormulario>): number | null`:**
   - Si `criterios.length === 0` o falta alguna puntuación numérica válida dentro de `[minimo, maximo]`, retorna `null`.
   - Calcula idénticamente a `Rubrica.CalcularPuntaje` en C# (`AwayFromZero` a 2 decimales):
     $$\text{total} = \sum_{c} \frac{\text{puntuacion}_c - c.\text{minimo}}{c.\text{maximo} - c.\text{minimo}} \cdot c.\text{peso}$$
     Redondeo `AwayFromZero`: `Math.sign(total) * Math.round(Math.abs(total) * 100) / 100` (usando entero en milésimas/centésimas o `Number((total).toFixed(2))` cuidando punto medio `.xx5` alejado de cero).
8. **`esEnlaceDocumentoSeguro(enlace: string): boolean`:**
   - Acepta rutas relativas que inicien con `/` (pero no `//`) o URLs parseables con protocolo `https:` o `http:`; rechaza `javascript:`, `data:`, `vbscript:` o cadenas vacías.

---

## 5. Diseño de componentes y flujos UI

### 5.1 `BandejaDelEvaluador.tsx`
- Carga `api.obtenerMiBandeja()` con `useCargaInicial`.
- KPIs resumidos con `TarjetaKpi`: *Total en bandeja*, *Pendientes* (`Asignada` o `EnBorrador`), *Evaluaciones adicionales* (`esAdicional === true`).
- Filtro rápido opcional en cliente por estado (`Todas`, `Asignada`, `EnBorrador`, `Enviada`) y/o adicionales.
- Tabla (`@/shared/ui` `Tabla`) con columnas:
  - Postulante (`nombreDelPostulante`, + `Insignia tono="alerta"` `"Evaluación adicional"` si `esAdicional`).
  - Universidad y carrera (`universidad` / `carrera`).
  - Declaración (`Insignia` según `declaracion`: `Pendiente` → `"alerta"`, `SinConflicto` → `"exito"`).
  - Estado (`Insignia`: `Asignada` → `"info"`, `EnBorrador` → `"neutro"`, `Enviada` → `"exito"`).
  - Fecha límite: si `esAdicional` mostrar `fechaLimiteAdicional` con aclaración *"Plazo adicional"*; si ordinaria mostrar `fechaLimiteDeRevision` + `revisionCerrada ? "Revisión cerrada" : ""`.
  - Acción: enlace (`Link`) `"Abrir evaluación"` hacia `/evaluacion/mis-evaluaciones/${fila.evaluacionId}`.
- Si no hay evaluaciones en bandeja, usa `EstadoVacio` (por ejemplo: *"No tienes evaluaciones asignadas por el momento"*).

### 5.2 `PuertaDeclaracionConflicto.tsx`
- Props: `evaluacion: MiEvaluacionDto`, `modo: "previo" | "tardio"`, `procesando: boolean`, `onDeclararSinConflicto?: () => Promise<void>`, `onDeclararConflicto: (solicitud: DeclaracionDeConflictoSolicitud) => Promise<void>`.
- En modo `"previo"`:
  - Si `puedeActuar === false`: muestra `Alerta tono="alerta"` informando si la revisión del ciclo ya cerró (sugerir contactar al Coordinador por mensajería, `FA-5`) o si la evaluación adicional venció (`RD-91`), sin habilitar botones de declaración.
  - Si `puedeActuar === true`: presenta las dos acciones claras:
    1. Botón primario `"No tengo conflicto de interés"` (ejecuta `onDeclararSinConflicto`).
    2. Sección/formulario `"Declarar conflicto de interés"`: selector `Campo elemento="seleccion"` de `CausaDeConflicto` + `Campo elemento="area"` para explicación (contador `0/1000`), validación con `validarDeclaracionDeConflicto` y botón peligro `"Confirmar conflicto de interés"` que abre un `Modal` de confirmación irreversible (*"Esta acción anulará tu evaluación, retirará la postulación de tu bandeja y no se puede deshacer"*).
- En modo `"tardio"` (cuando `declaracion === "SinConflicto"` y `puedeActuar === true`): muestra un panel colapsable o modal disparado por el botón secundario `"Declarar conflicto de interés"` con el mismo formulario validado y `Modal` irreversible (`CA-17.4` / `FA-2`).

### 5.3 `FormularioEvaluacion.tsx`
- Muestra en dos secciones claras:
  1. **Expediente del postulante:** tabla/lista de `expediente.datos` (`nombre`, `valor`) y listado de `expediente.documentos` (`nombre`, `tipo`, enlace seguro `<a href={...} target="_blank" rel="noopener noreferrer">` o texto plano si `esEnlaceDocumentoSeguro` es falso).
  2. **Rúbrica y calificación:**
     - Estado actual (`Insignia`), `borradorGuardadoEn` o `enviadaEn`, puntaje estimado en vivo (`formatearPuntaje` si todos los criterios tienen nota) o puntaje definitivo si está `Enviada`.
     - Por cada `CriterioDto` de `rubrica.criterios`: nombre, descripción, peso (`%`), rango permitido (`minimo`–`maximo`), `Campo` numérico de puntuación (`step="0.01"`, `readOnly`/`disabled` si `!editable`) y `Campo elemento="area"` de comentario (`maxLength={2000}` o validación explícita hasta 2000, mostrando contador).
     - Acciones (solo visibles si `estado !== "Enviada" && estado !== "Anulada" && evaluacion.puedeActuar`):
       - Botón secundario `"Guardar borrador"` (`PUT .../borrador`, permite notas parciales validando rango/decimales/largo).
       - Botón primario `"Enviar evaluación"` (valida completitud con `validarEnvioEvaluacion` y abre `Modal` irreversible mostrando puntaje estimado y advirtiendo que tras enviar será inmodificable; `cargando={enviando}` evita doble envío `FA-5`).

### 5.4 `PanelPuntuacionesDelComite.tsx`
- Reutilizable tanto en `DetalleDeMiEvaluacion` (`HU-19 CA-19.3`) como en `SeguimientoYCierreRevision` (`HU-19 paso 8`).
- Recibe `evaluaciones: EvaluacionDelComiteDto[]`.
- Renderiza tarjeta por evaluador con nombre, distintivo `"Tu evaluación"` si `esPropia === true`, puntaje calculado (`formatearPuntaje`) y tabla de criterios (`criterio`, `puntuacion`, `comentario`).

### 5.5 `DetalleDeMiEvaluacion.tsx`
- Flujo de carga determinista y seguro (respetando ceguera `RN-02` / `RN-08`):
  1. Llama `api.obtenerMiEvaluacion(evaluacionId)`. Si devuelve `404`, muestra `Alerta tono="peligro"` controlada (*"La evaluación no se encontró o no está asignada a tu usuario"*).
  2. Muestra cabecera con `nombreDelPostulante`, `universidad`, `carrera`, `estado`, `declaracion`, `esAdicional` y fecha límite aplicable.
  3. **Solo si `evaluacion.puedeVerExpediente === true`** (es decir `declaracion === "SinConflicto"` y `estado !== "Anulada"`), invoca `api.obtenerExpedienteDeMiEvaluacion(evaluacionId)`. Nunca lo invoca cuando `puedeVerExpediente === false`.
  4. Si `estado === "Anulada"` tras declarar conflicto tardío o previo: oculta expediente/formulario y muestra `Alerta` con enlace de regreso a `/evaluacion/mis-evaluaciones`.
  5. Visibilidad cruzada (`HU-19 CA-19.3`, `CA-22.5`): **únicamente** si `evaluacion.revisionCerrada && evaluacion.estado === "Enviada" && !evaluacion.esAdicional`, ofrece botón `"Ver puntuaciones del comité"` que llama `api.obtenerPuntuacionesDelComite(evaluacionId)` y renderiza `PanelPuntuacionesDelComite`. Si `revisionCerrada && evaluacion.esAdicional`, **no** ofrece ese botón ni llama al endpoint.

### 5.6 `SeguimientoYCierreRevision.tsx` (`/evaluacion/revision`)
- Usa `NavegacionFlujo1 pasoActual={3}` (con 4 pasos: Comité evaluador, Rúbrica, Asignación, Revisión).
- Carga `api.obtenerAvanceDeRevision(programa, ciclo)` cuando ambos UUIDs son válidos.
- Muestra:
  - KPIs (`TarjetaKpi`): Estado del período (`estadoPeriodo`), Fecha límite de revisión, Evaluaciones pendientes (`pendientes`).
  - `Alerta` de vencimiento si `!revisionCerrada && estadoPeriodo === "Abierto" && fechaLimiteDeRevision < ahora` (`FA-3`: recordando que la fecha venció pero el cierre es manual).
  - Alerta específica si `!puedeCerrarse && pendientes > 0`: `"Existen ${pendientes} evaluaciones pendientes de envío"`.
  - Tabla de `postulaciones` (`Tabla`) con columnas: Postulante, Asignadas / En borrador / Enviadas / Anuladas vs. Mínimo, Evaluadores pendientes (`evaluadoresPendientes.join(", ")`), Estado/Alertas (`Requiere reasignación`, `Sin evaluaciones asignadas` con enlace a `/evaluacion/asignaciones`, o `Completa`), y columna `"Evaluaciones"` (deshabilitada/oculta mientras `!revisionCerrada`; al estar `revisionCerrada`, botón `"Ver evaluaciones"` que despliega `PanelPuntuacionesDelComite` con `fila.evaluaciones`).
  - Botón primario `"Cerrar periodo de revisión"` (deshabilitado si `!avance.puedeCerrarse`) → abre `Modal` irreversible (*"Al cerrar el período de revisión no se admitirán nuevas asignaciones ni envíos ordinarios y los evaluadores podrán ver las puntuaciones del comité"*) → ejecuta `POST .../revision/cierre` → muestra `Alerta tono="exito"` con `cerradoEn` y `evaluadoresNotificados` y recarga el avance.
  - En estado `revisionCerrada === true`, muestra enlace destacado hacia `/evaluacion/ranking?programaId=...&cicloId=...`.

---

## 6. Mitigación de riesgos y compatibilidad hacia atrás

1. **No romper pruebas del Flujo 1:** `PanelEvaluacion.test.tsx` actualmente valida que un `MiembroDelComite` ve la vista de miembro sin llamadas de Coordinador. Al reemplazar `EntradaDelMiembro` para mostrar su bandeja real (exigiendo `conSegundoFactor`), actualizar `panelEvaluacion.test.tsx` explícitamente según las tareas TDD y mantener intactos los 12 métodos existentes de `ApiDeEvaluacion`.
2. **Ceguera estricta en red:** Las pruebas unitarias de `DetalleDeMiEvaluacion` deberán afirmar explícitamente con `expect(api.obtenerExpedienteDeMiEvaluacion).not.toHaveBeenCalled()` cuando `puedeVerExpediente === false` y `expect(api.obtenerPuntuacionesDelComite).not.toHaveBeenCalled()` cuando `esAdicional === true` o `revisionCerrada === false`.
3. **Resiliencia en formularios:** Ante cualquier error `422` o `409` al guardar borrador o enviar, conservar los valores digitados en `notasPorCriterio` para que el evaluador no pierda su trabajo; en `409` ofrecer recargar el estado actual.
