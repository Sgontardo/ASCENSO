# Design — Flujo 1 del Área 2 en Frontend: Comité Evaluador, Rúbrica y Asignación (`HU-14` a `HU-16`)

## Context

Ver motivación en [proposal.md](proposal.md) y requisitos observables en [specs/web-frontend/spec.md](specs/web-frontend/spec.md).
El microservicio `Ascenso.Evaluacion.Api` ya expone todos los endpoints de `HU-14` (`ComiteEvaluadorController`), `HU-15` (`RubricaController`) y `HU-16` (`AsignacionController`) protegidos por la política `CoordinadorDelPrograma` (rol `Coordinador` + claim `amr: otp` + alcance por `programas`) y con bitácora inmutable transaccional. La base de `src/Web/` ya provee `ShellDelPortal`, `GuardiaDeRuta`, `clienteHttp`, `ErrorDeApi` y los componentes del Design System en `src/Web/src/shared/ui/`.

Condicionantes actuales del entorno que moldean el diseño:
1. En desarrollo local sin API Gateway, `src/Web/` (`http://localhost:3000`) consume directamente `Ascenso.Evaluacion.Api` (`http://localhost:5002`), por lo que el microservicio necesita política CORS habilitada.
2. Los microservicios de Área 1 (listado de ciclos) y Área 3 (listado de programas) todavía no exponen catálogos unificados en el Gateway, por lo que el contexto `programaId` / `cicloId` en Flujo 1 debe resolverse de forma desacoplada sin acoplar `features/evaluacion/` a endpoints inexistentes.
3. `src/Evaluacion/Ascenso.Evaluacion.Api/appsettings.Development.json` ya define datos semilla de desarrollo (`programaId`: `8a2c5d10-3b4e-4f61-8c70-00000000c0a1`, `cicloId` actual: `8a2c5d10-3b4e-4f61-8c70-0000000026a1`, `cicloId` anterior: `8a2c5d10-3b4e-4f61-8c70-0000000025a1`).

## Goals / Non-Goals

**Goals:**
- Implementar las pantallas completas y responsivas de `HU-14`, `HU-15` y `HU-16` en `src/Web/` siguiendo arquitectura limpia por capas y el lenguaje ubicuo oficial (`docs/ddd/area-2/02-lenguaje-ubicuo.md`).
- Garantizar fidelidad 1:1 de contratos HTTP/JSON (camelCase), códigos de error `ProblemDetails` y reglas de negocio (`RN-02`, `RN-03`, `RN-06a`, `RN-06b`, `RN-07`, `RD-06` a `RD-08`, `RD-37` a `RD-55`).
- Reflejar en UI la exigencia de segundo factor (`requiereSegundoFactor`) en `GuardiaDeRuta` manteniendo la autorización real en el servidor.
- Habilitar CORS configurable en `Ascenso.Evaluacion.Api` para desarrollo local y pruebas E2E.

**Non-Goals:**
- Implementar pantallas del Flujo 2 (`HU-17` a `HU-19`) o Flujo 3 (`HU-20` a `HU-25`).
- Modificar entidades de dominio, comandos MediatR, migraciones o tablas de `Ascenso.Evaluacion`.
- Construir catálogos HTTP en Área 1 o Área 3; el adaptador de contexto permite conectarlos más adelante sin tocar las pantallas.

## Decisions

### 1. Arquitectura de capas y estructura de carpetas (`src/Web/src/`)

Se aplica una separación equivalente a **Arquitectura Hexagonal / Clean Frontend** dentro de `features/evaluacion/` para mantener la lógica pura independiente de React y del transporte HTTP, respetando DDD + lenguaje ubicuo:

```text
src/Web/src/
├── app/(portal)/evaluacion/
│   ├── page.tsx                                  # Entrada delgada Área 2 (PanelEvaluacion o vista miembro)
│   ├── comite/
│   │   ├── page.tsx                              # GuardiaDeRuta(Coordinador + 2FA) -> GestionComiteEvaluador
│   │   └── __tests__/comitePage.test.tsx
│   ├── rubrica/
│   │   ├── page.tsx                              # GuardiaDeRuta(Coordinador + 2FA) -> EditorRubrica
│   │   └── __tests__/rubricaPage.test.tsx
│   └── asignaciones/
│       ├── page.tsx                              # GuardiaDeRuta(Coordinador + 2FA) -> BandejaAsignacion
│       └── __tests__/asignacionesPage.test.tsx
└── features/evaluacion/
    ├── tipos.ts                                  # Contratos DTO y tipos de dominio UI (lenguaje ubicuo)
    ├── index.ts                                  # Exportaciones públicas de la feature
    ├── api/
    │   ├── evaluacionApi.ts                      # Adaptador HTTP (12 endpoints Flujo 1 sobre clienteHttp)
    │   ├── contextoEvaluacion.ts                 # Resolución desacoplada de programaId / cicloId
    │   └── __tests__/
    │       ├── evaluacionApi.test.ts
    │       └── contextoEvaluacion.test.ts
    ├── utils/
    │   ├── validacionRubrica.ts                  # Reglas puras HU-15 (suma centésimas, rangos, unicidad)
    │   ├── reglasAsignacion.ts                   # Reglas puras HU-16 (mínimo, excepción, lote atómico)
    │   └── __tests__/
    │       ├── validacionRubrica.test.ts
    │       └── reglasAsignacion.test.ts
    └── components/
        ├── NavegacionFlujo1.tsx                  # PasoAPaso + pestañas de flujo + selector contexto
        ├── PanelEvaluacion.tsx                   # Resumen Flujo 1 (Coordinador) / entrada Miembro
        ├── GestionComiteEvaluador.tsx            # HU-14
        ├── EditorRubrica.tsx                     # HU-15
        ├── BandejaAsignacion.tsx                 # HU-16
        ├── ModalSeleccionEvaluadores.tsx         # Modal de selección y excepción por postulación (HU-16)
        └── __tests__/
            ├── panelEvaluacion.test.tsx
            ├── gestionComiteEvaluador.test.tsx
            ├── editorRubrica.test.tsx
            └── bandejaAsignacion.test.tsx
```

**Alternativa descartada:** colocar llamadas `clienteHttp` y validaciones directamente en los componentes o páginas `app/`. Se descarta porque mezcla transporte, reglas de negocio y DOM, dificulta el TDD rápido y viola la regla de mantener rutas delgadas en `src/app/`.

### 2. Contratos HTTP y autorización por endpoint (12 endpoints del Flujo 1)

Todos los endpoints viven en `Ascenso.Evaluacion.Api` bajo el prefijo `/api/evaluacion/programas/{programaId}`. Todos exigen JWT válido emitido por Keycloak, rol `Coordinador`, claim `amr` con valor `otp` (`PoliticaCoordinadorDelPrograma`) y que `{programaId}` esté contenido en el claim `programas` del token (`AlcanceDelProgramaBehavior`, respondiendo `403` en caso contrario). `clienteHttp` inyecta automáticamente `Authorization: Bearer <token>` y `X-Correlation-Id`.

| Caso de uso | Método y Ruta | Request Body / Query | Response `200` (camelCase) | Errores y `ProblemDetails.title` |
|---|---|---|---|---|
| HU-14 · Ver comité | `GET /api/evaluacion/programas/{programaId}/comite` | — | `ComiteDto`: `{ programaId, jefaturaId, cumpleMinimoDeMiembros, miembros: [{ usuarioId, nombre, tipo, activo, esJefatura }] }` | `401`, `403` |
| HU-14 · Buscar candidatos | `GET /api/evaluacion/programas/{programaId}/comite/candidatos?texto={texto}` | Query `texto` (`<= 100` chars) | `CandidatosAlComiteDto`: `{ candidatos: [{ usuarioId, nombre, tipo }], mensaje }` | `400`, `401`, `403` |
| HU-14 · Agregar miembros | `POST /api/evaluacion/programas/{programaId}/comite/miembros` | `{ usuarioIds: string[] }` | `RespuestaDelComite`: `{ comite, advertencias: string[] }` | `400`, `401`, `403`, `409` (`Concurrencia.*`), `422` (`Comite.UsuarioSinRolDeEvaluador`) |
| HU-14 · Desactivar miembro | `POST /api/evaluacion/programas/{programaId}/comite/miembros/{usuarioId}/desactivacion` | Sin body (`undefined`) | `RespuestaDelComite`: `{ comite, advertencias: string[] }` | `401`, `403`, `404` (`Comite.*NoEncontrado`), `409` |
| HU-14 · Designar Jefatura | `PUT /api/evaluacion/programas/{programaId}/comite/jefatura` | `{ usuarioId: string }` | `RespuestaDelComite`: `{ comite, advertencias: string[] }` | `401`, `403`, `404` (`Comite.*NoEncontrado`), `409`, `422` (`Comite.MiembroNoActivo`) |
| HU-14 · Alerta reasignación | `GET /api/evaluacion/programas/{programaId}/evaluaciones/requieren-reasignacion` | — | `EvaluacionPorReasignarDto[]`: `[{ evaluacionId, postulacionId, evaluadorId, motivo, anuladaEn }]` | `401`, `403` |
| HU-15 · Ver rúbrica | `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/rubrica` | — | `RubricaDto`: `{ cicloId, programaId, estado, criterios: [{ criterioId, nombre, descripcion, peso, minimo, maximo }], umbralDeDiscrepancia, puntajeMinimoDeAprobacion, hayRubricaAnterior }` | `401`, `403`, `404` (`Ciclo.NoEncontrado`) |
| HU-15 · Copiar anterior | `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/rubrica/ciclo-anterior` | — | `200`: `RubricaAnteriorDto` (`{ cicloId, estado, criterios, umbralDeDiscrepancia, puntajeMinimoDeAprobacion }`) · `204`: `null` en adaptador | `401`, `403`, `404` (`Ciclo.NoEncontrado`) |
| HU-15 · Guardar rúbrica | `PUT /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/rubrica` | `{ criterios: [{ nombre, descripcion, peso, minimo, maximo }], umbralDeDiscrepancia, puntajeMinimoDeAprobacion }` | `RubricaDto` (estado `Vigente`) | `400`, `401`, `403`, `404`, `409`, `422` (`Rubrica.*`) |
| HU-16 · Bandeja asignación | `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/asignaciones` | — | `BandejaDeAsignacionDto`: `{ cicloId, estadoRubrica, esPrimeraAsignacion, fechaLimiteDeRevision, revisionCerrada, postulaciones: [{ postulacionId, postulanteId, nombreDelPostulante, recibidaEn, validas, anuladas, minimo, tieneExcepcion, requiereReasignacion }] }` | `401`, `403`, `404` (`Ciclo.NoEncontrado`) |
| HU-16 · Evaluadores disp. | `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/asignaciones/postulaciones/{postulacionId}/evaluadores-disponibles` | — | `EvaluadoresDisponiblesDto`: `{ postulacionId, evaluadores: [{ usuarioId, nombre, tipo }], mensaje }` | `401`, `403`, `404`, `422` (`Asignacion.PostulacionNoEnEvaluacion`) |
| HU-16 · Asignar lote | `POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/asignaciones` | `{ fechaLimiteDeRevision: string \| null, asignaciones: [{ postulacionId, evaluadorIds, justificacion }] }` | `AsignacionRealizadaDto`: `{ fechaLimiteDeRevision, evaluaciones: [{ evaluacionId, postulacionId, evaluadorId }] }` | `400`, `401`, `403`, `404`, `409` (`Concurrencia.*`), `422` (`Ciclo.*`, `Asignacion.*`) |

**Nota técnica de adaptador:** `clienteHttp.enviarPost(ruta, undefined)` no establece cabecera `Content-Type` ni envía cuerpo, coincidiendo con el endpoint `/desactivacion` sin `[FromBody]`. En `obtenerRubricaDelCicloAnterior`, si `clienteHttp.obtener` retorna `undefined` por código `204`, el adaptador devuelve `null`.

### 3. Lenguaje ubicuo y tipos en `tipos.ts`

Los nombres de tipos, propiedades y estados respetan estrictamente `docs/ddd/area-2/02-lenguaje-ubicuo.md` (evitando términos prohibidos como *Score*, *Review*, *Judge*, *Reviewer*, *Waitlist* o *Status* genérico):
- `TipoDeMiembro = "Interno" | "Externo"`
- `EstadoRubrica = "Borrador" | "Vigente" | "Congelada"`
- Se conservan exactamente los nombres de campos del backend en camelCase (`criterioId`, `umbralDeDiscrepancia`, `puntajeMinimoDeAprobacion`, `esPrimeraAsignacion`, `fechaLimiteDeRevision`, `requiereReasignacion`, etc.).

### 4. Reglas puras y precisión numérica (patrones Strategy / Specification en utilidades)

- **Aritmética decimal exacta en `validacionRubrica.ts`:** JavaScript representa decimales en binario (`33.33 + 33.33 + 33.34` puede producir imprecisiones). Todas las sumas y verificaciones de hasta 2 decimales se calculan en **centésimas enteras** (`Math.round(valor * 100)`), validando:
  - Cantidad de criterios `>= 1` y cada criterio con `nombre.trim()` y `descripcion.trim()` no vacíos (largo máximo `100` y `1000` respectivamente, alineado con `GuardarRubricaDelCicloValidator`).
  - Unicidad de `nombre.trim().toLowerCase()` (`RD-42`).
  - Máximo 2 decimales (`esHastaDosDecimales(n)` comparando `Math.abs(n * 100 - Math.round(n * 100)) < 1e-9`) para `peso`, `minimo`, `maximo`, `umbralDeDiscrepancia` y `puntajeMinimoDeAprobacion` (`RD-43`).
  - `peso > 0 && peso <= 100`, `minimo >= 0`, `maximo > minimo`.
  - `sumaEnCentesimas === 10000`; si difiere, emite exactamente `"La suma de los pesos debe ser exactamente 100%. Suma actual: {X}%"` (formateando `{X}` sin ceros sobrantes cuando es entero o hasta 2 decimales, ej. `95` o `99.5` o `33.33`, idéntico a `RubricaErrors.Formatear`).
  - `umbralDeDiscrepancia` obligatorio entre `0` y `100`; `puntajeMinimoDeAprobacion` opcional y, si se provee, entre `0` y `100` (`RD-08`).
- **Máquina de estados en UI (`EditorRubrica`):**
  - `Borrador`: editable + botón "Copiar del ciclo anterior" visible si `hayRubricaAnterior === true`. Al guardar con éxito pasa a `Vigente`.
  - `Vigente`: editable sin copia anterior. Se conserva en memoria la última `rubricaVigente` recibida del servidor; si un `PUT` retorna `422`/`400`, el estado mostrado sigue siendo `Vigente` (`RD-40`) y se ofrece acción para restablecer la versión vigente guardada.
  - `Congelada`: vista de solo lectura + `Alerta` informativa con el texto exacto `"La rúbrica está congelada porque la evaluación del ciclo ya comenzó."` (`RN-06b`).
- **Reglas de asignación en `reglasAsignacion.ts` (`HU-16`):**
  - **Precondiciones globales:** bloqueado si `estadoRubrica === "Borrador"` (`RD-41`) o `revisionCerrada === true` (`RD-55`).
  - **Primera asignación (`RD-47`, `CA-16.5`):** exige `fechaLimiteDeRevision` posterior a `ahora`; en asignaciones posteriores envía `null`.
  - **Por postulación:** deduplica `evaluadorIds` (`FA-6`); calcula `totalValido = postulacion.validas + evaluadorIds.length`. Si está marcada en el lote con `evaluadorIds.length === 0`, exige elegir al menos un evaluador. Si `totalValido === 1 && !postulacion.tieneExcepcion`, exige `justificacion.trim().length > 0` (máx. 1000 chars); si falta o es solo espacios, emite `"Debe justificar la excepción de evaluador único"` (`CA-16.2`, `FA-2`). Si `totalValido >= 2 || postulacion.tieneExcepcion`, omite la obligatoriedad de justificación (`RD-53`).

### 5. Resolución desacoplada del contexto Programa / Ciclo (`contextoEvaluacion.ts`)

Mientras Áreas 1 y 3 no expongan sus endpoints de listado en el Gateway, `contextoEvaluacion.ts` encapsula la resolución de `{ programaId, cicloId }`:
1. Prioriza los query params `?programaId=<uuid>&cicloId=<uuid>` de la URL (permitiendo navegar entre Panel → Comité → Rúbrica → Asignaciones manteniendo el mismo ciclo).
2. Si falta `programaId`, usa el primer programa del JWT (`usuario.programas[0]`) o `NEXT_PUBLIC_EVALUACION_PROGRAMA_DEFECTO`.
3. Si falta `cicloId`, usa `NEXT_PUBLIC_EVALUACION_CICLO_DEFECTO` si está configurado o permite al Coordinador ingresarlo/aplicarlo mediante un `Campo` UUID validado en `NavegacionFlujo1`.
4. **Alineación de `usuariosDePrueba.ts`:** `prueba-coordinador`, `prueba-miembro` y `prueba-jefatura` pasan de `"programa-demo"` al UUID `"8a2c5d10-3b4e-4f61-8c70-00000000c0a1"` para coincidir con el seed de `Ascenso.Evaluacion.Api/appsettings.Development.json` (Guid válido requerido por los `[Route(".../{programaId:guid}")]`).

**Alternativa descartada:** hardcodear un UUID dentro de los componentes de UI. Se descarta porque mezclaría datos de prueba con código de producción; centralizarlo en `contextoEvaluacion.ts` permite reemplazar la fuente en un único archivo cuando el catálogo del Gateway esté disponible.

### 6. Guardia 2FA (`GuardiaDeRuta.tsx`) y separación de roles en `/evaluacion`

- `GuardiaDeRuta` agrega la prop opcional `requiereSegundoFactor?: boolean` (por defecto `false`, 100% retrocompatible con rutas existentes). Cuando `requiereSegundoFactor` es `true` y `!usuario.conSegundoFactor`, renderiza `AccesoDenegado` con mensaje explícito de verificación en dos pasos requerida y no renderiza `children`, evitando consultas innecesarias a la API.
- `/evaluacion/comite`, `/evaluacion/rubrica` y `/evaluacion/asignaciones` usan `<GuardiaDeRuta rolesPermitidos={["Coordinador"]} requiereSegundoFactor>`.
- `/evaluacion/page.tsx` delega en `PanelEvaluacion`: si el usuario tiene rol `Coordinador`, exige `conSegundoFactor` para mostrar el flujo de preparación y consultar la API; si solo tiene `MiembroDelComite`, muestra la tarjeta de acceso a sus evaluaciones (Flujo 2) sin disparar peticiones de Coordinador.

### 7. Diseño visual alineado al Design System (`src/shared/ui/`)

- Se reutilizan `PasoAPaso`, `TarjetaKpi`, `Tabla` (con `estadoDeFila: (p) => (p.requiereReasignacion ? "alerta" : "normal")`), `Insignia`, `Campo`, `Boton`, `Modal`, `Alerta` y `EstadoVacio` sin agregar librerías de UI externas ni colores hexadecimales fuera de los tokens en `globals.css`.
- El detalle de selección de evaluadores por postulación en `HU-16` se implementa en `ModalSeleccionEvaluadores.tsx` usando `Modal`, manteniendo `BandejaAsignacion.tsx` enfocado en el lote y las reglas de estado del ciclo.

### 8. Política CORS en `Ascenso.Evaluacion.Api`

- En `Program.cs` se registra `AddCors` leyendo orígenes permitidos desde `Cors:OrigenesPermitidos` (array en `appsettings`) o la variable `CORS_ORIGENES_PERMITIDOS` (lista separada por comas). En entorno `Development`, si no se configuran explícitamente, permite `http://localhost:3000`.
- Configuración de la política: `WithOrigins(origenes)`, `AllowAnyMethod()`, `WithHeaders("Authorization", "Content-Type", "X-Correlation-Id")` y `WithExposedHeaders("X-Correlation-Id")`.
- Middleware `app.UseCors(...)` ubicado **antes** de `app.UseAuthentication()` y `app.UseAuthorization()` para que las peticiones preflight `OPTIONS` respondan correctamente sin requerir token Bearer.

## Risks / Trade-offs

- **Ausencia temporal de selector automático de ciclos de Área 1** → Mitigado aislando la obtención de `{ programaId, cicloId }` en `contextoEvaluacion.ts` y preservando parámetros en URL; al integrar Área 1 solo se amplía ese adaptador.
- **Formato numérico local (`es-VE` coma vs punto en `<input type="number">`)** → Mitigado aceptando entradas numéricas estándar de HTML (`step="0.01"`) y mostrando mensajes formateados con `validacionRubrica.ts` consistentes con el backend.
- **Sincronización entre modo simulado del frontend y JWT real del backend** → Mitigado documentando en `.env.example` cómo apuntar a Keycloak/API real y alineando el `programaId` semilla en `usuariosDePrueba.ts`, aclarando que contra el backend real el JWT debe traer `amr: ["otp"]` y rol `Coordinador`.
- **Concurrencia optimista (`409 Conflict`) en asignaciones o cambios simultáneos de comité** → Mitigado preservando el lote en memoria tras `409` y ofreciendo acción explícita de recarga de bandeja/comité.
