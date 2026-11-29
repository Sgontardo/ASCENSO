# Design: HU-22 Resolver una discrepancia

## Context

Ver `proposal.md` (motivación y alcance) y `specs/evaluacion/spec.md` (contrato observable y RD-91 a RD-95). La implementación actual de `src/Evaluacion` condiciona estas decisiones:

- `Evaluacion` solo conoce la asignación ordinaria y no tiene `EsAdicional` ni fecha propia (`src/Evaluacion/Ascenso.Evaluacion.Domain/Evaluaciones/Evaluacion.cs`). Sus reglas rechazan cualquier declaración con revisión Cerrada y cualquier borrador o envío si el periodo no está Abierto.
- `ServicioDeAsignacion.EvaluadoresDisponibles` ya implementa activos − conflictos − quienes tuvieron cualquier evaluación de la postulación (`src/Evaluacion/Ascenso.Evaluacion.Domain/Evaluaciones/ServicioDeAsignacion.cs`). El índice único `(postulacion_id, evaluador_id)` ya existe (`src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Persistencia/EvaluacionDbContext.cs`).
- `Discrepancia` solo centraliza `DecisionJustificada`; no hay método de resolución (`src/Evaluacion/Ascenso.Evaluacion.Domain/Rankings/ValoresDelRanking.cs`). `ServicioDeConsolidacion` conserva únicamente esa forma y reevalúa las demás (`src/Evaluacion/Ascenso.Evaluacion.Domain/Rankings/ServicioDeConsolidacion.cs`). PostgreSQL ya persiste `discrepancia_forma` y `discrepancia_justificacion`.
- `Ranking.AplicarConsolidacion` calcula y registra `RankingConsolidado` y `DiscrepanciaDetectada` a partir de las discrepancias pendientes (`src/Evaluacion/Ascenso.Evaluacion.Domain/Rankings/Ranking.cs`). Si se llamara primero a `Recalcular` y después se resolviera, el outbox podría alertar una discrepancia que ya no es pendiente al terminar la operación.
- El envío ordinario no recalcula ranking (`src/Evaluacion/Ascenso.Evaluacion.Application/MisEvaluaciones/Registrar/RegistrarEvaluacion.cs`). La consolidación consulta Áreas 1 y 3 antes de tomar `FOR UPDATE` sobre el ciclo (`src/Evaluacion/Ascenso.Evaluacion.Application/Rankings/Consolidar/ConsolidarEvaluaciones.cs`). Las lecturas de revisión son `AsNoTracking` (`src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Persistencia/LecturaDeEvaluaciones.cs`), por lo que no verían el puntaje aún no guardado de la adicional sin una composición en memoria.
- Los comandos del evaluador bloquean evaluación → ciclo (`src/Evaluacion/Ascenso.Evaluacion.Application/MisEvaluaciones/EvaluacionDelUsuario.cs`); consolidar y emitir bloquean el ciclo. La unidad de trabajo escribe agregados, bitácora y outbox en una sola transacción (`src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Persistencia/UnidadDeTrabajo.cs`).
- `PoliticaDeVisibilidad` actualmente permite puntuaciones cruzadas a toda evaluación propia Enviada con revisión Cerrada (`src/Evaluacion/Ascenso.Evaluacion.Domain/Visibilidad/PoliticaDeVisibilidad.cs`), lo que rompería CA-22.5 para una adicional.
- La bandeja y las proyecciones solo transportan la fecha del periodo (`src/Evaluacion/Ascenso.Evaluacion.Application/Abstracciones/PuertosDelEvaluador.cs`). Hangfire ya ejecuta una alerta horaria como Sistema (`src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Mensajeria/TrabajoAlertarRevisionesVencidas.cs`; `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/DependencyInjection.cs`).
- `EvaluacionAdicionalSolicitada` y `DiscrepanciaResuelta` ya están en el modelo de eventos (`docs/ddd/area-2/13-eventos-de-dominio.md:24-25`); el aviso de la primera al miembro ya figura en el catálogo de Área 6 (`docs/ddd/area-6/15-eventos-de-dominio.md:75-79`). `Ascenso.Comunicaciones` sigue siendo un change abierto y no existe en `src/`.
- El puerto `IConflictosDelCoordinador` está previsto (`docs/ddd/area-2/12-servicios-fabricas-y-repositorios.md:94-100`), pero no existe en el código. El conflicto del Coordinador es con la persona y permanece en ciclos siguientes (`docs/ddd/area-7/02-lenguaje-ubicuo.md:33-35`), distinto del alcance por ciclo de los conflictos de evaluadores.

Restricciones: DDD + Hexagonal, dominio sin infraestructura, CQRS, TDD, microservicio `Ascenso.Evaluacion`, EF Core/PostgreSQL, JWT Keycloak con rol y `amr: otp`, bitácora y outbox transaccionales. No se creará un estado `Vencida`: los únicos estados de evaluación siguen siendo Asignada, En borrador, Enviada y Anulada. La postulación permanece En evaluación y el ranking conserva Preliminar → Emitido.

## Goals / Non-Goals

**Goals:**

- Completar el ciclo de vida de una evaluación adicional y las dos formas de resolución sin tocar evaluaciones Enviadas anteriores.
- Hacer atómicos envío adicional, consolidado, recálculo, resolución, bitácora y eventos finales coherentes.
- Exponer consulta y comandos CQRS con autorización y conflictos verificados en servidor, persistencia aditiva y alerta de vencimiento idempotente.
- Mantener intactos los comportamientos de evaluaciones ordinarias y las reglas de recálculo de HU-21.

**Non-Goals:**

- Crear otro microservicio, una nueva tecnología de mensajería, consumidores de Comunicaciones o clientes de Identidad para otras operaciones.
- Introducir una entidad o estado de Postulación, una máquina de estados paralela para la marca o un estado de evaluación no oficial.
- Crear endpoints de edición, exclusión o borrado de evaluaciones, ni anular una adicional Enviada para deshacer una resolución.
- Duplicar endpoints del evaluador para adicionales: se reutilizan expediente, declaraciones, borrador, envío y bandeja existentes.
- Incorporar las pantallas Next.js, resolver los casos límite de HU-23 o delegar la decisión a un `ResponsableAlterno` (HU-79).

## Decisions

### 1. `Evaluacion` distingue la adicional sin crear otro agregado ni estado

Se amplía el agregado existente, como ya prevé `docs/ddd/area-2/08-agregado-evaluacion.md:13-18,56-69`:

| Miembro | Regla |
|---|---|
| `EsAdicional` | `false` en todas las filas actuales y en `Asignar`; `true` solo en `AsignarAdicional` |
| `FechaLimiteAdicional?` | Obligatoria y futura al crear la adicional; nula en ordinarias |
| `VencimientoNotificadoEn?` | Marca técnica para una sola alerta; no es un estado de negocio |
| `AsignarAdicional(...)` | Nace Asignada y registra `EvaluacionAdicionalSolicitada`, no `EvaluadorAsignado` |

`EvaluacionAdicionalSolicitada` incluye `EvaluacionId`, `ProgramaId`, `CicloId`, `PostulacionId`, `EvaluadorId`, `FechaLimite` y `OcurridoEn`; los ids de programa y ciclo permiten alcance, bitácora y composición del aviso. `FechaLimite` se reutiliza como VO y se añade una consulta pura de vencimiento (`Valor > ahora` significa vigente).

Las reglas temporales quedan en la raíz:

- **Declarar:** una ordinaria exige periodo Abierto. Una adicional solo declara en Asignada o En borrador y antes de su fecha propia. Con revisión Cerrada, una adicional ya Enviada no puede declarar conflicto ni cambiar su declaración: evita anular una evaluación que ya resolvió.
- **Borrador/envío:** una ordinaria exige periodo Abierto. Una adicional exige declaración sin conflicto y fecha propia vigente; conserva todas las validaciones de HU-18 y su transición a Enviada. Al vencer se rechaza sin mutar notas, puntaje ni estado.
- **Vencimiento:** un método de dominio registra la alerta solo si es adicional, está Asignada o En borrador, la fecha llegó y no había aviso. No cambia `Estado` ni reabre `PeriodoDeRevision`.

**Alternativas descartadas:** un agregado `SolicitudDeEvaluacionAdicional` duplicaría la máquina y el índice de `Evaluacion`; un estado `Vencida` rompe los estados oficiales; permitir declarar conflicto tras Enviada obligaría a revertir una resolución no contemplada por la HU.

### 2. Elegibilidad y una sola vía activa (`RD-93`)

`ServicioDeAsignacion.EvaluadoresDisponibles` se reutiliza tanto en la consulta como en el comando para no divergir. Un método de dominio de asignación adicional valida que el elegido esté en ese conjunto y crea la evaluación mediante `AsignarAdicional`; no llama a `CicloDeEvaluacion.RegistrarAsignacion` ni valida el mínimo de HU-16.

Una especificación de dominio `EvaluacionAdicionalVigente` evalúa las evaluaciones de la postulación ya cargadas y determina si existe una adicional Asignada o En borrador no vencida comparando exclusivamente `FechaLimiteAdicional.Valor > ahora` (con `ahora` de `IReloj`) y **nunca** `VencimientoNotificadoEn != null`, de modo que una adicional vencida desbloquee inmediatamente otra solicitud o FA-1 sin esperar al trabajo horario de Hangfire. `Ranking.AsegurarResolucionPendiente(postulacionId, evaluacionesDeLaPostulacion, decisor, conflictos, ahora)` centraliza para ambas vías:

1. estado Preliminar;
2. posición existente con discrepancia sin resolver;
3. ausencia de otra adicional vigente según esa especificación;
4. ausencia de conflicto del decisor con el `PostulanteId` de esa posición.

Application solo carga y pasa los agregados: no calcula `hayAdicionalVigente` ni reproduce la regla. Una adicional vencida o Anulada no bloquea las opciones. Esto impide que una confirmación deje el ranking listo para emitir mientras otra adicional sigue pudiendo llegar, y que dos adicionales compitan por resolver la misma marca.

`PedirEvaluacionAdicional` y `ConfirmarPuntajeEnDiscrepancia` consultan el conflicto externo antes de bloquear y después toman el ciclo con `ICicloDeEvaluacionRepository.ObtenerParaModificar` (`FOR UPDATE`). Solo entonces leen las evaluaciones y ejecutan `AsegurarResolucionPendiente`. Ese bloqueo —el mismo punto de serialización que consolidar y emitir— es la garantía RD-93 frente a solicitudes simultáneas, incluso con evaluadores distintos. El índice único `(postulacion_id, evaluador_id)` solo evita duplicar el mismo par y queda como protección adicional de integridad, no como mecanismo de exclusión entre vías.

**Alternativas descartadas:** anular automáticamente una adicional pendiente al confirmar (la HU no autoriza ese descarte); permitir que “la última decisión gane” (puede emitir un ranking y luego recibir otra adicional); reutilizar `ServicioDeAsignacion.Asignar` (rechaza el cierre y aplica un mínimo que no corresponde); confiar en el índice único para impedir dos adicionales (no cubre evaluadores distintos).

### 3. Decisión justificada sin recalcular (`CA-22.2`, `CA-22.3`)

`Discrepancia` incorpora `FormaEvaluacionAdicional = "EvaluacionAdicional"` junto a la constante existente. Una operación interna de `PosicionEnRanking` reemplaza el VO conservando `Diferencia` y fijando `Resuelta`, forma y justificación; no toca `PuntajeConsolidado` ni evaluaciones.

`Ranking.ResolverDiscrepanciaPorDecision(postulacionId, justificacion, evaluacionesDeLaPostulacion, decisor, conflictos, ahora)` delega en `AsegurarResolucionPendiente` las validaciones de la decisión 2 y registra `DiscrepanciaResuelta`. `Justificacion.Crear` se reutiliza (`src/Evaluacion/Ascenso.Evaluacion.Domain/Comun/Justificacion.cs`) y su fallo se traduce a un error específico de discrepancia; una justificación vacía no produce mutación ni evento.

El evento nuevo contiene `CicloId`, `ProgramaId`, `PostulacionId`, `Forma`, `Justificacion?`, `EvaluacionAdicionalId?`, `ActorId` y `OcurridoEn`. `ActorId` es el Coordinador para una decisión justificada y el miembro que envió la adicional para esa forma de resolución; no se presenta al evaluador como “decisor”, porque su envío desencadena la resolución automática. No se emite `RankingConsolidado` al confirmar porque no cambia el consolidado. Los recálculos posteriores ya conservan `DecisionJustificada` (`ServicioDeConsolidacion.cs:27-35`).

Se añaden los VOs previstos `Decisor` y `ConflictosDelDecisor`, pero el caso de uso solo construye el rol Coordinador; la Jefatura no queda autorizada por esta HU.

### 4. Recálculo y resolución por adicional como una sola operación de `Ranking` (`RD-92`, `RD-95`)

`AplicarConsolidacion` se divide conceptualmente en dos fases, sin alterar el resultado de `Consolidar` ni `Recalcular`:

1. calcular resultados y reemplazar posiciones/casos límite;
2. registrar eventos a partir de las discrepancias pendientes finales.

Para la adicional se añade `Ranking.RecalcularYResolverPorEvaluacionAdicional(...)`:

1. exige Preliminar, revisión Cerrada y discrepancia pendiente antes de calcular;
2. guarda la discrepancia previa como referencia de auditoría;
3. ejecuta la misma consolidación y línea de corte de HU-20;
4. si la posición vuelve a tener discrepancia, la marca resuelta con `EvaluacionAdicional`; si el nuevo rango ya no supera el umbral, no crea una marca artificial;
5. registra `DiscrepanciaResuelta` con el id de la adicional;
6. genera `RankingConsolidado` y `DiscrepanciaDetectada` solo para las discrepancias que siguen pendientes al final, excluyendo la postulación recién resuelta.

Así, CA-22.1 termina con consolidado 71,67 y marca retirada aunque el rango siga en 25,00. Una consolidación manual posterior vuelve a evaluar `EvaluacionAdicional` por RD-87 y puede reabrir la marca: son dos momentos deliberadamente distintos. El resumen y `CantidadDeDiscrepancias` reflejan el estado final, evitando una alerta falsa al Coordinador.

**Alternativas descartadas:** conservar siempre `EvaluacionAdicional` (rompe HU-21 FA-3); resolver solo si el nuevo rango queda dentro del umbral (rompe CA-22.1); llamar a `Recalcular` y resolver después (deja eventos intermedios con una discrepancia falsa); emitir una detección y su resolución para la misma ejecución (ruido de auditoría y alertas contradictorias).

### 5. Orquestación del envío adicional sin guardado prematuro ni llamadas bajo bloqueo

La preparación de entradas de `ConsolidarEvaluacionesHandler` (`ConsolidarEvaluaciones.cs:70-106`) se extrae a un servicio de aplicación reutilizable, sin anidar un comando MediatR dentro de otro:

- `PrepararDatos(programaId, cicloId)`: valida el ciclo, consulta postulaciones En evaluación y condiciones del Área 3 antes de bloqueos.
- `ComponerEntradas(datos, evaluaciones)`: forma `PostulacionAConsolidar` y `CondicionesDeOtorgamiento` con la misma validación de montos y puntajes de HU-20.

El flujo de `EnviarEvaluacion` ordinario permanece igual. Para una adicional:

1. una lectura inicial **sin tracking (`AsNoTracking` mediante puerto de lectura)** verifica dueño y tipo para conocer programa/ciclo y preparar los datos externos antes de bloquear, evitando que el `ChangeTracker` de EF Core devuelva una entidad en caché al ejecutar `ObtenerParaModificar` (`FOR UPDATE`) en el paso 2;
2. se toma la adicional con `FOR UPDATE` y el ciclo con `FOR UPDATE` (no solo `FOR SHARE`), en ese orden, y se vuelve a validar dueño, tipo, vigencia y notas;
3. `evaluacion.Enviar(...)` calcula el puntaje en memoria;
4. se leen las demás evaluaciones y se sustituye la proyección de esta adicional por el agregado ya Enviado. Esto evita depender de `ILecturaDeRevision`, cuyo `AsNoTracking` aún no vería el cambio no guardado;
5. se carga el ranking y se invoca `RecalcularYResolverPorEvaluacionAdicional` con todas las entradas;
6. `TransaccionBehavior` y `UnidadDeTrabajo` confirman una única vez evaluación, ranking, bitácora y outbox.

La respuesta existente `EvaluacionEnviadaDto` no cambia; el cliente obtiene el ranking actualizado con la consulta ya existente. Los errores de Área 1/3 ocurren antes de mutar la evaluación. La consolidación y emisión se serializan por el mismo ciclo; la alerta de vencimiento solo toma la evaluación y no introduce el orden inverso de bloqueos.

**Alternativas descartadas:** `SaveChanges` antes de recalcular (dos puntos de confirmación y rollback incompleto); enviar `ConsolidarEvaluaciones` por MediatR dentro del envío (transacciones y behaviors anidados); recalcular solo una posición (rompe el recálculo completo de HU-20 FA-6 y puede dejar casos límite obsoletos).

### 6. Conflicto del Coordinador mediante ACL de Área 7

Se crea en Application `IConflictosDelCoordinador`, que devuelve un `ConflictosDelDecisor` para un usuario y postulante. Los comandos lo consultan antes del bloqueo del ciclo y pasan ese resultado al guardia de dominio. La consulta HTTP/ACL es la única fuente de lectura de este change: no se almacena una segunda verdad local ni se reutiliza el puerto de conflictos de evaluadores, cuyo alcance es por ciclo.

El adaptador HTTP `ConflictosDelCoordinadorHttp` vive en Infrastructure siguiendo exactamente el mismo patrón `D-A2-08` que `CatalogoDePostulacionesHttp` y `CondicionesDelProgramaHttp` (`src/Evaluacion/Ascenso.Evaluacion.Infrastructure/DependencyInjection.cs`): usa `AREA7_CONFLICTOS_URL` agregada sin valor a `.env.example`, permite `ConflictosDelCoordinadorSimulado` explícito únicamente en Development/pruebas y falla de forma cerrada fuera de Development si falta la configuración (nunca interpreta ausencia de configuración como “sin conflicto”).

El contrato HTTP exacto del endpoint definitivo de Área 7 se encapsula en `ConflictosDelCoordinadorHttp` con un contrato REST provisional documentado (ruta y DTO externo), permitiendo completar, probar con Docker/Keycloak y archivar HU-22 sin quedar bloqueada hasta que Área 7 confirme el endpoint final; cuando se confirme, solo se ajusta el adaptador sin tocar dominio, puertos ni specs.

**Alternativa descartada:** una proyección local alimentada por `ConflictoDeCoordinadorDeclarado`. Aunque `docs/ddd/area-2/13-eventos-de-dominio.md:43` la menciona, el transporte entre microservicios sigue pendiente (`docs/ddd/area-2/18-decisiones-y-supuestos.md:103`) y una proyección podría quedar desactualizada justo al decidir. Las tareas corregirán `12` y `13-eventos` para declarar la consulta HTTP/ACL como fuente única de esta HU; no se implementará esa proyección ni se interpretará la ausencia de eventos como ausencia de conflicto.

### 7. Consulta de discrepancia y API del Coordinador

`ObtenerDiscrepancia` usa lecturas CQRS para ranking y evaluaciones, pero carga comité/evaluaciones de la postulación cuando debe calcular elegibles con el mismo servicio de dominio. Devuelve solo Enviadas anteriores con evaluador, notas y puntaje, más consolidado, diferencia, umbral, adicional vigente y fecha, elegibles y las acciones permitidas. Si no hay elegibles, el DTO expone la alternativa de confirmar o incorporar un miembro (FA-3). La consulta también verifica el conflicto del Coordinador y responde acceso denegado sin exponer evaluaciones ni elegibles; los comandos aplican la misma restricción.

Se agregan al `RankingController` existente (`src/Evaluacion/Ascenso.Evaluacion.Api/Controllers/RankingController.cs`) estas rutas:

| Método y ruta bajo `/api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking` | Caso de uso | Autorización y respuestas |
|---|---|---|
| `GET /postulaciones/{postulacionId}/discrepancia` | `ObtenerDiscrepancia` | JWT Keycloak, rol Coordinador, `amr: otp` y programa a cargo; 200, 401, 403, 404 |
| `POST /postulaciones/{postulacionId}/evaluaciones-adicionales` | `PedirEvaluacionAdicional` | Misma política y alcance + sin conflicto; 200, 400, 401, 403, 404, 409, 422 |
| `POST /postulaciones/{postulacionId}/confirmacion-puntaje` | `ConfirmarPuntajeEnDiscrepancia` | Misma política y alcance + sin conflicto; 200, 400, 401, 403, 404, 409, 422 |

La solicitud de adicional contiene `evaluadorId` y `fechaLimite`; la de confirmación, `justificacion` (máximo 1.000 caracteres, recortada). Las respuestas devuelven el recurso creado o la posición resuelta con su forma; los ids del actor siempre salen del JWT. `General.AccesoDenegado` se usa para conflicto/alcance (403), `*.NoEncontrado` para otro programa o recursos inexistentes (404), `Concurrencia.*` para carreras (409), `Validacion.*` para forma (400) y los demás errores de negocio para 422, conforme a `src/Evaluacion/Ascenso.Evaluacion.Api/Http/ResultadoHttp.cs`.

Los endpoints del miembro no cambian de ruta ni política: `MisEvaluacionesController` conserva rol Miembro del comité + OTP (`src/Evaluacion/Ascenso.Evaluacion.Api/Controllers/MisEvaluacionesController.cs`). La proyección de bandeja añade `EsAdicional`, fecha propia y si puede actuar; el campo de fecha existente presenta la fecha aplicable. No hay ningún endpoint de Coordinador `PUT`, `PATCH` o `DELETE` para evaluaciones Enviadas; las pruebas de OpenAPI y de dominio verifican CA-22.4.

### 8. Ceguera y lecturas del evaluador adicional

`PoliticaDeVisibilidad.PuedeVerPuntuacionesCruzadas` rechaza una adicional antes de evaluar el atajo de Enviada + revisión Cerrada; `ObtenerPuntuacionesDelComite` devuelve ese error sin leer las demás puntuaciones. El expediente ya filtra `NotasDe` por dueño (`src/Evaluacion/Ascenso.Evaluacion.Application/MisEvaluaciones/Consultas/ConsultasDelEvaluador.cs`), por lo que se conserva y se prueba que nunca agrega antecedentes.

`EvaluacionEnRevision` y `EvaluacionDelEvaluador` se amplían de forma aditiva con `EsAdicional` y `FechaLimiteAdicional`, para mostrar la fecha correcta y distinguir las reglas de la bandeja. La bandeja sigue incluyendo no Anuladas vencidas, pero informa que ya no admiten acción; no inventa un estado de presentación incompatible.

### 9. Vencimiento idempotente con Hangfire (`RD-94`)

Se añade `AlertarEvaluacionesAdicionalesVencidas` y un trabajo horario equivalente al existente, con actor Sistema, `[DisableConcurrentExecution]` y sin reintento automático. El repositorio toma con `FOR UPDATE` las adicionales Asignadas/En borrador con `fecha_limite_adicional <= ahora` y `vencimiento_notificado_en IS NULL`.

El método de dominio de la decisión 1 guarda solo `VencimientoNotificadoEn` y registra el nuevo evento `EvaluacionAdicionalVencida` con programa, ciclo, postulación, evaluación, evaluador, fecha límite y ocurrencia. La unidad de trabajo lo deja en bitácora y outbox; Comunicaciones podrá traducirlo al aviso al Coordinador responsable. No se toca ranking ni consolidado: la marca ya existente sigue bloqueando emisión y la fecha vencida habilita otra solicitud o FA-1. El aviso se registra como evento operativo adicional; no sustituye ninguno de los dos eventos exigidos por la HU.

Se documenta el nuevo disparador en `docs/ddd/area-2/13-eventos-de-dominio.md` y `docs/ddd/area-6/15-eventos-de-dominio.md`, sin implementar Comunicaciones.

### 10. Persistencia aditiva y compatibilidad

Migración EF Core `Hu22ResolucionDeDiscrepancias`, esquema `evaluacion`:

| Objeto | Cambio |
|---|---|
| `evaluacion.es_adicional` | `boolean NOT NULL DEFAULT false`; las filas actuales quedan ordinarias |
| `evaluacion.fecha_limite_adicional` | `timestamptz NULL`, VO anidado; obligatoria solo cuando `es_adicional = true` |
| `evaluacion.vencimiento_notificado_en` | `timestamptz NULL`, idempotencia del aviso |
| Índice de vencimiento | Sobre fecha para adicionales pendientes sin aviso; no sustituye el único `(postulacion_id, evaluador_id)` |
| Restricción de forma | Una ordinaria no tiene fecha adicional; una adicional siempre la tiene |

No se cambian tablas de ranking: `discrepancia_forma` y `discrepancia_justificacion` ya existen (`src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Persistencia/EvaluacionDbContext.cs`). El serializador descubre los nuevos eventos por reflexión (`src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Mensajeria/SerializadorDeEventos.cs`), y cada uno lleva `ProgramaId` para bitácora. Los mensajes `RankingConsolidado` conservan su esquema; solo cambia su contenido final en esta operación.

Patrones aplicados: Aggregate y State Machine (`Evaluacion`, `Ranking`), Value Object (`FechaLimite`, `Justificacion`, `Decisor`, `ConflictosDelDecisor`), Domain Service (`ServicioDeAsignacion`, `ServicioDeConsolidacion`), Specification (precondiciones y emisión), Policy (`PoliticaDeVisibilidad`), Factory Method (`AsignarAdicional`), Domain Events, CQRS, ACL, Transactional Outbox y AOP mediante behaviors.

### 11. Reglas implícitas fijadas por este diseño

- **RD-91 — Excepción cerrada y fecha propia:** solo la adicional de HU-22 puede declarar, guardar y enviar con revisión Cerrada, antes de su fecha; no reabre el periodo ni relaja a las ordinarias. Una Enviada no admite nuevas declaraciones.
- **RD-92 — Resolución inmediata vs. reevaluación posterior:** el envío de la adicional asignada resuelve en ese momento aunque el nuevo rango supere el umbral (CA-22.1); una consolidación posterior la reevalúa por RD-87.
- **RD-93 — Una sola vía activa:** una adicional vigente impide otra solicitud o decisión justificada; al vencer o quedar Anulada se habilitan ambas. La regla se evalúa en dominio con las evaluaciones cargadas y se serializa con `FOR UPDATE` sobre el ciclo, incluso si las solicitudes eligen evaluadores distintos. Solo el envío de esa adicional puede resolver por `EvaluacionAdicional`.
- **RD-94 — Vencimiento sin estado nuevo:** se avisa una vez por evaluación y se conserva Asignada/En borrador; vencida no admite más acción y ya no bloquea otra vía de resolución.
- **RD-95 — Eventos del estado final:** en el envío que recalcula y resuelve, `RankingConsolidado`, su cantidad/resumen y `DiscrepanciaDetectada` se calculan después de resolver, sin alertar esa postulación ni emitir detección/resolución contradictorias para ella.

Estas reglas y los nuevos eventos/contratos se incorporarán a `docs/ddd/area-2/08`, `09`, `11`, `12`, `13`, `14`, `15`, `16` y `18`, y al catálogo de `docs/ddd/area-6/15`.

## Risks / Trade-offs

- **[CA-22.1 puede volver a quedar En discrepancia en una consolidación posterior]** → Es el efecto explícito de RD-87 + RD-92, no una inconsistencia accidental. Se prueban ambos momentos y se muestra la última forma de resolución en el detalle para que el equipo no la “corrija” cambiando CA-22.1 o HU-21 FA-3.
- **[Una implementación ingenua publica una alerta antes de resolver]** → Refactor de eventos al estado final y prueba que cuenta, resumen y outbox no contienen la postulación resuelta, mientras otras discrepancias sí se conservan.
- **[El puntaje Enviado aún no existe en PostgreSQL al recalcular]** → Sustitución en memoria de la proyección de la adicional y prueba de integración CA-22.1 antes del único `SaveChanges`; nunca un guardado prematuro.
- **[Datos externos consultados antes del bloqueo pueden quedar desactualizados]** → Se reutiliza el snapshot y el compromiso de HU-20; no hay transacción distribuida. Una consolidación posterior toma condiciones vigentes. No se retienen bloqueos durante HTTP.
- **[Bloqueos cruzados entre envío, solicitud, recálculo y emisión]** → Orden uniforme evaluación → ciclo para el envío; `FOR UPDATE` sobre el ciclo antes de validar la vía en ambos comandos del Coordinador; vencimiento solo evaluación. Pruebas concurrentes PostgreSQL con evaluadores distintos y ausencia de estados imposibles.
- **[El contrato de conflictos de Área 7 no está implementado]** → Puerto estable, dobles en pruebas y simulado solo en desarrollo; configuración obligatoria y fallo cerrado en producción. Completar el adaptador al confirmar el contrato sin tocar dominio ni specs.
- **[Comunicaciones aún no consume los nuevos eventos]** → Este change verifica bitácora/outbox y deja el catálogo actualizado; no introduce SignalR/correo en Evaluación ni bloquea su despliegue autónomo.
- **[El evento de vencimiento amplía la bitácora más allá de los dos eventos explícitos]** → Se clasifica como alerta operativa de RF-26, no como una tercera forma de resolución. Las dos entradas exigidas conservan nombres y contenido.
- **[Migración y eventos nuevos durante rollback]** → Primero se revierte la aplicación dejando columnas aditivas; el modelo anterior las ignora. Drenar o conservar el despachador compatible antes de volver a una versión que no reconozca los tipos de evento. La migración `down` solo se ejecuta tras respaldo y decisión explícita.

## Migration Plan

1. **Contratos previos (sin bloqueo):** `ConflictosDelCoordinadorHttp` se implementa con contrato HTTP provisional documentado, `AREA7_CONFLICTOS_URL` en `.env.example` (fallo cerrado fuera de Development) y `ConflictosDelCoordinadorSimulado` para Development/pruebas (`D-A2-08`), permitiendo desplegar y verificar HU-22 de forma autónoma sin cambios en Áreas 1, 3 o 7.
2. **Consumidores (cuando exista el despliegue real):** Comunicaciones/Auditoría deben tolerar primero `EvaluacionAdicionalSolicitada`, `DiscrepanciaResuelta` y `EvaluacionAdicionalVencida`. En el estado actual, sin `Ascenso.Comunicaciones`, Evaluación se verifica de forma autónoma contra bitácora/outbox y el publicador de log.
3. **Base de datos:** aplicar la migración aditiva antes del código que escribe las columnas. Los registros anteriores reciben `es_adicional = false` y conservan nulos; no hay backfill de rankings ni evaluaciones.
4. **Aplicación:** desplegar `Ascenso.Evaluacion`, luego habilitar el trabajo Hangfire y comprobar consulta, ambas resoluciones, ceguera, bloqueo de emisión y vencimiento. Ejecutar toda la solución y E2E con PostgreSQL/Keycloak reales.
5. **Rollback:** drenar outbox o mantener temporalmente el despachador compatible; revertir primero la aplicación. Las columnas adicionales pueden quedar sin impacto. Revertir la migración únicamente con respaldo y aprobación, pues eliminaría datos de adicionales y marcas de vencimiento.

## Open Questions

- Contrato HTTP exacto de Área 7 para consultar `ConflictoDeInteres(declarante, postulante)` y su mecanismo de autenticación service-to-service. No altera los requisitos ni el diseño interior: queda encapsulado en el adaptador de `IConflictosDelCoordinador`, con fallo cerrado hasta confirmarlo.
