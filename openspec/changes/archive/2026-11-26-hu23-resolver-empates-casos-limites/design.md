# Design: HU-23 Resolver empates y casos límite en la línea de corte

## Context

Ver `proposal.md` (motivación y alcance) y `specs/evaluacion/spec.md` (requisitos observables y `RD-96` a `RD-101`). La base existente en `src/Evaluacion` condiciona estas decisiones:

- `PoliticaDeLineaDeCorte` ya detecta y crea `CasoLimite.Empate(...)` y `CasoLimite.PresupuestoInsuficiente(...)` al consolidar (`src/Evaluacion/Ascenso.Evaluacion.Domain/Rankings/PoliticaDeLineaDeCorte.cs:114-132`). Sin embargo, cuando en un empate `grupo.Count <= cupoRestante` pero `montoGrupo > presupuestoRestante`, hoy fija `cuposEnDisputa = Math.Min(cupoRestante, grupo.Count)` sin verificar cuántos integrantes del grupo caben realmente juntos en `presupuestoRestante`.
- `CasoLimite` hoy solo tiene `Id`, `Tipo`, `PostulacionesInvolucradas`, `CuposEnDisputa`, `PresupuestoRestante` y `Resuelto`, con `BloqueaEmision => Tipo == Empate && !Resuelto`, sin registrar quién resolvió ni las justificaciones (`src/Evaluacion/Ascenso.Evaluacion.Domain/Rankings/Ranking.cs:64-98`).
- `Ranking.Emitir` y `PuedeEmitirse` ya respetan `c.BloqueaEmision`, de modo que resolver un `Empate` desbloquea la emisión automáticamente al quedar `Resuelto = true`. `PresupuestoInsuficiente` sigue siendo opcional para emitir (`RD-84`), pero al resolverse debe marcarse `Resuelto = true` y reubicar la línea de corte según HU-23 FA-1 / CA-23.4.
- `ComiteEvaluador` ya almacena `JefaturaId` (miembro activo único del programa, HU-14 CA-14.3) y expone `EsMiembroActivo` y `EsJefatura` (`src/Evaluacion/Ascenso.Evaluacion.Domain/Comites/ComiteEvaluador.cs:22,81-98`).
- `Decisor`, `RolDecisor` (`Coordinador | JefaturaDelComite`) y `ConflictosDelDecisor` ya existen en `src/Evaluacion/Ascenso.Evaluacion.Domain/Rankings/ValoresDelRanking.cs:72-102`.
- `IConflictosDelCoordinador` consulta conflictos permanentes del Coordinador en Área 7 (`src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Identidad/ConflictosDelCoordinador.cs`), mientras `IEvaluacionRepository.MiembrosConConflictoCon(postulanteId, cicloId)` devuelve los miembros del comité con conflicto en el ciclo.
- `RankingController` actualmente exige `PoliticaCoordinadorDelPrograma` en todo el controlador (`src/Evaluacion/Ascenso.Evaluacion.Api/Controllers/RankingController.cs:20`). `ConfiguracionDeSeguridad` valida JWT Keycloak con roles de `realm_access` y `amr: otp` (`src/Evaluacion/Ascenso.Evaluacion.Api/Seguridad/ConfiguracionDeSeguridad.cs:35-55`).

Restricciones: DDD + Hexagonal, dominio sin infraestructura, CQRS, TDD, microservicio `Ascenso.Evaluacion`, EF Core/PostgreSQL, JWT Keycloak con rol y `amr: otp`, bitácora transaccional inmutable, sin notificaciones (`Notificación: ninguna`), y sin modificar evaluaciones Enviadas ni el estado `En evaluación` de las postulaciones.

## Goals / Non-Goals

**Goals:**

- Permitir al Coordinador responsable o a la Jefatura activa del comité consultar y resolver casos límite (`Empate` y `PresupuestoInsuficiente`) con justificación obligatoria, validación estricta de cupo/presupuesto y verificación de conflictos de interés.
- Ajustar `PoliticaDeLineaDeCorte` para que en empates acotados por presupuesto `CuposEnDisputa` nunca exceda los que realmente caben juntos en `PresupuestoRestante`.
- Actualizar en memoria y base de datos las ubicaciones (`DentroDelCorte` / `ListaDeEspera`), el orden de posiciones, `LineaDeCorte` y los metadatos de resolución en `CasoLimite`, registrando `CasoLimiteResuelto` en bitácora sin generar notificaciones.
- Serializar la resolución contra consolidaciones, recálculos, emisiones y resoluciones concurrentes mediante `FOR UPDATE` sobre el ciclo.

**Non-Goals:**

- Conformar o gestionar la `ListaDeEspera` posterior a la emisión (HU-24, HU-25) ni emitir ofertas (Área 3).
- Permitir a la Jefatura consolidar (`POST /consolidacion`), emitir (`POST /emision`) o resolver discrepancias (HU-22 sigue siendo exclusiva del Coordinador).
- Enviar notificaciones a postulantes o miembros del comité al resolver un caso límite (HU-23 especifica `Notificación: ninguna`).
- Modificar contratos externos de Área 1, Área 3, Área 6 o Área 7.

## Decisions

### 1. Política de autorización `CoordinadorOJefaturaDelComite` y `ResolutorDeDecisor` (`CA-23.5`, `RD-99`)

- En `src/Evaluacion/Ascenso.Evaluacion.Api/Seguridad/ConfiguracionDeSeguridad.cs` (y `ClaimsDeAscenso`) se añade la política `CoordinadorOJefaturaDelComite`: usuario autenticado, con `amr: otp`, que posea el rol `Coordinador` **o** `MiembroDelComite`.
- En `RankingController`:
  - `GET /ranking` y las nuevas rutas `GET /casos-limite/{casoLimiteId}` y `POST /casos-limite/{casoLimiteId}/resolucion` usan `[Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorOJefaturaDelComite)]`.
  - `POST /consolidacion`, `POST /emision` y los 3 endpoints de HU-22 (`/discrepancia`, `/evaluaciones-adicionales`, `/confirmacion-puntaje`) conservan explícitamente `[Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorDelPrograma)]`.
- En `Application`, como `AlcanceDelProgramaBehavior` solo valida `IRequiereProgramaACargo` (cuando el usuario tiene rol `Coordinador`), los nuevos comandos/consultas accesibles por Jefatura (`ObtenerCasoLimite`, `ResolverCasoLimite` y `ObtenerRanking`) delegan en un colaborador de aplicación `ResolutorDeDecisor`:
  - Si `usuario.Rol == RolCoordinador`: exige `usuario.TieneProgramaACargo(programaId)` (si no → `Error.AccesoDenegado`, 403); devuelve `new Decisor(usuario.Id, RolDecisor.Coordinador)`.
  - Si `usuario.Rol == RolMiembroDelComite`: carga el `ComiteEvaluador` del programa; exige `comite is not null && comite.EsMiembroActivo(usuario.Id) && comite.EsJefatura(usuario.Id)` (si no → `Error.AccesoDenegado`, 403); devuelve `new Decisor(usuario.Id, RolDecisor.JefaturaDelComite)`.
  - Cualquier otro rol → `Error.AccesoDenegado` (403).
- Antes de validar `ResolutorDeDecisor`, se verifica `ICatalogoDeCiclos.ObtenerDelPrograma(cicloId, programaId)` (o pertenencia al programa) conforme a `RD-46` para responder 404 cuando el ciclo no pertenece al programa indicado.

**Alternativas descartadas:** crear un rol separado `"JefaturaDelComite"` en Keycloak (rompería HU-14, donde la jefatura es un `MiembroDelComite` designado dinámicamente por programa en `ComiteEvaluador.JefaturaId`); abrir todo `RankingController` a miembros sin jefatura (rompe CA-23.5).

### 2. Verificación de conflictos de interés según rol del decisor (`FA-4`, `RD-100`)

El decisor no puede tener conflicto con **ninguno** de los postulantes involucrados en el caso límite (ni con las postulaciones posteriores candidatas en `PresupuestoInsuficiente`):

- Si `Decisor.Rol == RolDecisor.Coordinador`: consulta `IConflictosDelCoordinador.Obtener(decisor.UsuarioId, postulanteId)` **antes** de tomar `FOR UPDATE` sobre el ciclo, acumulando los `PostulanteId` conflictivos en `ConflictosDelDecisor`. Si Área 7 falla, la operación falla de forma cerrada (`Error.AccesoDenegado`).
- Si `Decisor.Rol == RolDecisor.JefaturaDelComite`: consulta `IEvaluacionRepository.MiembrosConConflictoCon(postulanteId, cicloId)` para cada postulante involucrado y agrega los conflictos en `ConflictosDelDecisor` cuando el conjunto incluya `decisor.UsuarioId`.
- El agregado `Ranking.ResolverCasoLimite` (y `ObtenerCasoLimiteHandler` en consulta) rechaza con `Error.AccesoDenegado` (`"El decisor tiene conflicto de interés con uno o más postulantes involucrados; debe resolver el otro rol."`, HTTP 403) cuando `conflictos.TieneConflictoCon(...)` es verdadero para cualquiera de los involucrados/seleccionados.

### 3. Cálculo realizable de `CuposEnDisputa` en `PoliticaDeLineaDeCorte` (`RD-96`)

Cuando un grupo empatado (`grupo.Count >= 2`) no cabe completo y al menos una postulación cabe en `presupuestoRestante`, `PoliticaDeLineaDeCorte` calcula el máximo de integrantes de ese grupo que podrían caber juntos:

```csharp
var maxPorPresupuesto = 0;
var acumulado = Dinero.Cero;
foreach (var monto in grupo.Select(x => x.Dato.MontoEstimado).OrderBy(m => m.Valor))
{
    var siguiente = acumulado.Sumar(monto);
    if (!siguiente.CabeEn(presupuestoRestante)) break;
    acumulado = siguiente;
    maxPorPresupuesto++;
}
var cuposEnDisputa = Math.Min(cupoRestante, Math.Min(grupo.Count - 1, maxPorPresupuesto));
```

De este modo:
- En un empate puro por cupo (CA-23.1: 3 postulantes con presupuesto suficiente y 1 cupo), `cuposEnDisputa = 1`.
- En un empate donde quedan 2 cupos pero el presupuesto solo alcanza para 1 beca del grupo (HU-20 FA-3: *"compiten por el último cupo o por el presupuesto restante"*), `cuposEnDisputa = 1`, haciendo siempre factible la selección de exactamente `N` postulaciones.

### 4. Modelo de dominio de `ResolverCasoLimite` y reordenamiento (`RD-96`, `RD-97`, `RD-98`)

En `src/Evaluacion/Ascenso.Evaluacion.Domain/Rankings/ValoresDelRanking.cs`:

- `SeleccionJustificada(PostulacionId PostulacionId, Justificacion Justificacion)` — VO validado; también helper de dominio o error `RankingErrors.JustificacionDeDecisionFinalRequerida` con el mensaje exacto `"Es obligatorio justificar la decisión final"` (FA-3).
- `ResolucionDeCasoLimite(UsuarioId DecisorId, RolDecisor Rol, IReadOnlyList<PostulacionId> Seleccionadas, IReadOnlyDictionary<PostulacionId, string> JustificacionesPorPostulacion, string? JustificacionGeneral, DateTimeOffset ResueltoEn)` (propiedad nullable en `CasoLimite`, sustituyendo el setter simple de `Resuelto` por método interno `MarcarResuelto(...)`).

En `Ranking.ResolverCasoLimite(CasoLimiteId casoId, IReadOnlyList<SeleccionJustificada> seleccionadas, IReadOnlyList<PostulacionId> ordenListaDeEspera, string? justificacionGeneral, Decisor decisor, ConflictosDelDecisor conflictos, DateTimeOffset ahora)`:

1. Exige `Estado == EstadoRanking.Preliminar` (si `Emitido` → `RankingErrors.YaEmitido`).
2. Localiza el `CasoLimite` por `casoId` (si no existe → `RankingErrors.CasoLimiteNoEncontrado`; si `caso.Resuelto` → `RankingErrors.CasoLimiteYaResuelto`).
3. Verifica conflictos contra todos los `PostulanteId` de `caso.PostulacionesInvolucradas` y de `seleccionadas`; si hay conflicto → `Error.AccesoDenegado`.
4. **Si `caso.Tipo == TipoDeCasoLimite.Empate` (`RD-96`):**
   - Exige `seleccionadas.Count == caso.CuposEnDisputa` (`FA-2`, `CA-23.2`), sin ids repetidos y todas pertenecientes a `caso.PostulacionesInvolucradas`.
   - Exige justificación no vacía para cada seleccionada (FA-3: `"Es obligatorio justificar la decisión final"`).
   - Valida presupuesto: `Dinero.Sumar(montosSeleccionadas).CabeEn(presupuestoRestante)` (y cupo restante ≥ `seleccionadas.Count`; si excede → `FA-5` con el monto disponible).
   - Las `M - N` empatadas no seleccionadas forman el bloque inicial de `ListaDeEspera`: si `ordenListaDeEspera` no está vacío, debe ser una permutación exacta de esas `M - N` postulaciones (si no, error de validación de dominio); si viene vacío, conserva su orden determinístico previo (`Posicion` ascendente).
5. **Si `caso.Tipo == TipoDeCasoLimite.PresupuestoInsuficiente` (`RD-97`):**
   - Permite `seleccionadas.Count == 0` (dejar el cupo sin asignar, exigiendo `justificacionGeneral` no vacía → si falta, `"Es obligatorio justificar la decisión final"`) **o** `seleccionadas.Count >= 1` (hasta `cupoRestante`) elegidas de las posiciones actualmente en `UbicacionRespectoDelCorte.ListaDeEspera` que **no** estén en `caso.PostulacionesInvolucradas`, cada una con justificación no vacía y cuya suma de montos quepa en `presupuestoRestante` (`FA-5`).
   - Las `caso.PostulacionesInvolucradas` (las que no cupieron por presupuesto) permanecen/quedan **primeras en `ListaDeEspera`** (`CA-23.4`, `FA-1`).
6. **Reubicación y recálculo de corte (`RD-98`):**
   - Se actualizan las ubicaciones a `DentroDelCorte` para las `seleccionadas`.
   - Se ordenan las posiciones: primero todas las `DentroDelCorte` (por `Posicion` previa ascendente), luego `ListaDeEspera` colocando en primer lugar las `M - N` no seleccionadas del empate (en `ordenListaDeEspera`) o las `PostulacionesInvolucradas` de `PresupuestoInsuficiente`, seguidas del resto de `ListaDeEspera` manteniendo su orden relativo, y por último las `BajoPuntajeMinimo`. Se renumera `Posicion = 1.._posiciones.Count`.
   - Se recalcula `LineaDeCorte`: `ultimaPosicionDentro`, `cupoUsado = Seleccionadas.Count`, `presupuestoUsado = suma(Montos de Seleccionadas)`.
   - Se marca `caso.MarcarResuelto(resolucion)`.
   - Se registra el evento de dominio `CasoLimiteResuelto(CicloId, ProgramaId, caso.Id, caso.Tipo, decisor.UsuarioId, decisor.Rol, caso.PostulacionesInvolucradas, idsSeleccionadas, justificaciones, ordenFinalListaEspera, ahora)` — que la unidad de trabajo persiste en `bitacora` (y outbox hacia auditoría sin disparar notificaciones, conforme a HU-23).

### 5. Consulta, comandos, concurrencia y API (`RD-101`)

- **Consulta `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/casos-limite/{casoLimiteId}`** (`ObtenerCasoLimite`):
  - Valida ciclo del programa (`RD-46`), `ResolutorDeDecisor`, existencia de `Ranking` (`Preliminar`) y `CasoLimite`, y conflictos del decisor (`FA-4` → 403 sin revelar datos).
  - Carga evaluaciones Enviadas con comentarios y nombres de evaluadores para mostrar la ficha de cada postulación involucrada (puntaje, evaluaciones + comentarios, monto estimado) y, cuando es `PresupuestoInsuficiente`, la lista de postulaciones de `ListaDeEspera` cuyo monto estimado cabe en `PresupuestoRestante` (`candidatasQueCaben`).
- **Comando `POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/casos-limite/{casoLimiteId}/resolucion`** (`ResolverCasoLimite`):
  - Body JSON: `{ "seleccionadas": [{ "postulacionId": "...", "justificacion": "..." }], "ordenListaDeEspera": ["..."], "justificacionGeneral": "..." }`.
  - Flujo de ejecución en handler:
    1. `ICatalogoDeCiclos.ObtenerDelPrograma` (`RD-46`).
    2. `ResolutorDeDecisor` (`Coordinador` o `JefaturaDelComite` activa).
    3. Lectura sin bloqueo del ranking para conocer involucrados + `ConflictosDelDecisor` **fuera de cualquier bloqueo** (para Área 7 cuando es Coordinador).
    4. Toma `ICicloDeEvaluacionRepository.ObtenerParaModificar` (`FOR UPDATE` sobre el ciclo, `RD-101`).
    5. Carga `Ranking` rastreado, recalcula `ConflictosDelDecisor` si es Jefatura (o reutiliza el del Coordinador si no cambió la composición), invoca `ranking.ResolverCasoLimite(...)` y devuelve `RankingDto.Desde(ranking)`.
    6. `TransaccionBehavior` + `UnidadDeTrabajo` confirman en la misma transacción `ranking`, `caso_limite`, `posicion_en_ranking`, `bitacora` (`CasoLimiteResuelto`) y `outbox` (`xmin` en `Ranking` como red de seguridad).

| Método y ruta bajo `/api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking` | Caso de uso | Autorización y respuestas |
|---|---|---|
| `GET /` (existente) | `ObtenerRanking` | `CoordinadorOJefaturaDelComite` (`amr: otp`), 200, 401, 403, 404 |
| `GET /casos-limite/{casoLimiteId}` | `ObtenerCasoLimite` | `CoordinadorOJefaturaDelComite` (`amr: otp`) + sin conflicto, 200, 401, 403, 404 |
| `POST /casos-limite/{casoLimiteId}/resolucion` | `ResolverCasoLimite` | `CoordinadorOJefaturaDelComite` (`amr: otp`) + sin conflicto, 200, 400, 401, 403, 404, 409, 422 |

*Nota de errores HTTP:* mantener mapeo consistente de `ResultadoHttp`: acceso/conflicto/rol no autorizado → `403`, otro programa/caso inexistente → `404`, carrera EF/concurrencia → `409`, formato inválido → `400`, reglas de negocio (FA-2, FA-3, FA-5, emitido, ya resuelto) → `422`.

### 6. Persistencia aditiva y contrato de eventos

Migración EF Core `Hu23ResolucionDeCasosLimite`, esquema `evaluacion`, sobre la tabla `caso_limite`:

| Columna nueva | Tipo | Contenido |
|---|---|---|
| `decisor_id` | `uuid NULL` | `UsuarioId` del decisor |
| `decisor_rol` | `varchar(40) NULL` | `Coordinador` \| `JefaturaDelComite` |
| `resolucion_seleccionadas` | `jsonb NULL` | Lista ordenada de `PostulacionId` seleccionadas |
| `resolucion_justificaciones` | `jsonb NULL` | Mapa `PostulacionId → texto` de justificaciones |
| `resolucion_justificacion_general` | `varchar(1000) NULL` | Justificación general (p. ej. FA-1 sin asignar cupo) |
| `resuelto_en` | `timestamptz NULL` | Fecha y hora de la resolución |

`PosicionEnRanking` conserva sus columnas existentes; el orden actualizado se persiste actualizando `posicion` y `ubicacion`. `Ranking.LineaDeCorte` persiste `ultima_posicion_dentro`, `cupo_usado` y `presupuesto_usado` en `evaluacion.ranking`.

### 7. Reglas implícitas fijadas para implementación (`RD-96` a `RD-101`)

- **RD-96 — Empate realizable y selección exacta:** en `Empate`, `CuposEnDisputa` (`N`) no supera ni `cupoRestante` ni la cantidad máxima de integrantes del grupo que caben juntos en `PresupuestoRestante`; el decisor debe seleccionar exactamente `N` postulaciones involucradas con justificación no vacía por cada una y dentro del presupuesto restante.
- **RD-97 — Presupuesto insuficiente opcional con justificación:** en `PresupuestoInsuficiente`, el decisor puede dejar el cupo sin asignar con justificación obligatoria, o seleccionar `1..cupoRestante` postulaciones posteriores de `ListaDeEspera` que quepan juntas en el presupuesto restante (cada una justificada); las postulaciones que no cupieron quedan primeras en `ListaDeEspera`.
- **RD-98 — Reubicación y renumeración tras resolver:** las seleccionadas pasan a `DentroDelCorte`, las empatadas no seleccionadas encabezan `ListaDeEspera` en el orden indicado por el decisor (o en su orden previo si no se indica), se renumeran todas las posiciones `1..total` y se recalcula `LineaDeCorte`; `Recalcular` (HU-20 FA-6) reemplaza las resoluciones si se vuelve a consolidar un ranking `Preliminar`.
- **RD-99 — Acceso compartido Coordinador / Jefatura activa:** solo el Coordinador responsable del programa o el miembro activo designado como `JefaturaId` del comité del programa (con JWT y `amr: otp`) pueden consultar `GET /ranking` y resolver casos límite; un miembro sin jefatura recibe 403 y no puede consolidar ni emitir.
- **RD-100 — Conflicto del decisor sobre todos los involucrados:** el decisor no puede tener conflicto con ninguno de los postulantes involucrados ni seleccionados (consultado en Área 7 para Coordinador y en conflictos del ciclo para Jefatura); si existe conflicto, se rechaza con 403 para que decida el otro rol.
- **RD-101 — Serialización de resoluciones con `FOR UPDATE`:** `ResolverCasoLimite` consulta ciclo y conflictos externos fuera del bloqueo y luego toma `CicloDeEvaluacion` con `FOR UPDATE` en la misma transacción, serializándose con consolidaciones, emisiones y resoluciones concurrentes.

## Risks / Trade-offs

- **[Coordinador vs. Jefatura consultando conflictos por fuentes distintas]** → Se encapsula en `ResolutorDeConflictosDelDecisor` en Application: Área 7 para Coordinador (permanente) e `IEvaluacionRepository.MiembrosConConflictoCon` para Jefatura (ciclo actual), manteniendo los puertos separados sin acoplar `Domain` a infraestructura.
- **[Validar `Justificacion` vacía vs. mensaje exacto FA-3 `"Es obligatorio justificar la decisión final"`]** → `Ranking.ResolverCasoLimite` devuelve `RankingErrors.JustificacionDeDecisionFinalRequerida` con ese texto exacto tanto para `Empate` como para `PresupuestoInsuficiente`; el validador FluentValidation solo valida formato básico (p. ej. largo máximo 1000 y tipos UUID no vacíos) o el comando delega el texto vacío al negocio/validador usando exactamente el mismo mensaje `"Es obligatorio justificar la decisión final"`.
- **[Renumeración de `PosicionEnRanking` owned por EF Core]** → EF Core mapea `Posiciones` con clave compuesta `(CicloId, PostulacionId)`, por lo que cambiar `Posicion` y `Ubicacion` sobre entidades existentes en `_posiciones` actualiza filas sin romper la clave primaria. Se cubrirá con prueba de ida y vuelta en PostgreSQL real.
- **[Un caso `Empate` resuelto seguido de un `Recalcular` manual]** → Si el Coordinador vuelve a consolidar (`HU-20 FA-6`), el ranking `Preliminar` se recalcula con las evaluaciones/condiciones vigentes (`RD-98`), documentado explícitamente para evitar inconsistencias si cambian montos o puntajes.

## Migration Plan

1. **Base de datos:** generar y aplicar la migración aditiva `Hu23ResolucionDeCasosLimite` en `evaluacion.caso_limite` (solo columnas nullable). Los casos límite anteriores conservan `NULL` en resolución sin afectar datos previos.
2. **Aplicación:** desplegar `Ascenso.Evaluacion`; los consumidores del outbox que ya ignoran eventos que no consumen toleran `CasoLimiteResuelto` (solo auditoría, sin notificaciones).
3. **Rollback:** revertir aplicación primero; las columnas nullable adicionales no afectan versiones previas.

## Open Questions

- Ninguna pendiente: todas las reglas de negocio y seguridad quedaron definidas a partir de HU-23 y de la arquitectura existente en `Ascenso.Evaluacion`.
