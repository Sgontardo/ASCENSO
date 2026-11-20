# Design: HU-16 Asignar postulaciones a evaluadores

## Context

Ver `proposal.md` (Why) y `specs/evaluacion/spec.md` (requisitos). Estado actual de `src/Evaluacion`:

- **`ComiteEvaluador` (HU-14):** completo. Expone `EsMiembroActivo` y `Miembros`.
- **`Evaluacion` (HU-14):** mínima. Solo tiene la transición `AnularPorDesactivacionDelMiembro` y una fábrica interna `Restaurar` para pruebas. No tiene `PostulanteId`.
- **`CicloDeEvaluacion` (HU-15):** tiene la rúbrica y un `RegistrarAsignacion(ahora)` mínimo que solo congela (RD-06, RD-41). No tiene periodo de revisión ni excepciones.
- **Infraestructura compartida:**
  - Behaviors `RegistroTecnico` → `AlcanceDelPrograma` → `Validacion` → `Transaccion`. `TransaccionBehavior` confirma solo si el `Result` es éxito.
  - Unidad de trabajo con bitácora y outbox por evento (D-A2-03, D-A2-09).
  - Puerto `ICatalogoDeCiclos`, con la extensión `ObtenerDelPrograma` (RD-46).
  - `ResultadoHttp` (`*NoEncontrado` → 404, `Concurrencia.*` → 409, `Validacion.*` → 400, el resto → 422).

Modelo de referencia:
- `docs/ddd/area-2/07-agregado-ciclo-de-evaluacion.md`, `08-agregado-evaluacion.md`, `11-value-objects.md`, `12-servicios-fabricas-y-repositorios.md` (`ServicioDeAsignacion`), `13-eventos-de-dominio.md` y `15-consistencia-y-concurrencia.md`.
- Reglas en `16-trazabilidad-reglas.md`: RD-47 a RD-55 son de esta HU.
- Decisiones transversales D-A2-01 a D-A2-10 en `18-decisiones-y-supuestos.md`.

Restricciones:
- Las postulaciones son del Área 1, que aún no publica su API.
- La HU-17 (declarar conflicto) todavía no existe, así que hoy ninguna evaluación queda Anulada por conflicto.
- La notificación la envía el Área 6.

## Goals / Non-Goals

**Goals:**
- `CicloDeEvaluacion` con periodo de revisión, fecha límite y excepciones de evaluador único, sin romper las pruebas de la HU-15.
- Fábrica `Evaluacion.Asignar` y servicio de dominio `ServicioDeAsignacion` con todas las reglas de la HU, probados sin base de datos.
- Comando atómico de asignación y dos consultas (bandeja y evaluadores disponibles), expuestos por la API con autorización en cada endpoint.

**Non-Goals:**
- Declarar conflicto (HU-17), evaluar (HU-18) y cerrar el periodo de revisión (HU-19). Aquí solo se lee el conflicto y se respeta el periodo cerrado.
- Cambiar la fecha límite después de la primera asignación: no está en la HU (RD-47).
- Agrupar las notificaciones por evaluador y los recordatorios previos al cierre: son del Área 6 (RF-31).
- Pantallas de Next.js.

## Decisions

### 1. `CicloDeEvaluacion`: periodo de revisión y excepciones (máquina de estados)
Value Objects nuevos (`sealed record`, se validan al nacer y devuelven `Result`):
- `FechaLimite.Crear(valor, ahora)`: falla con `Ciclo.FechaLimiteNoFutura` si `valor <= ahora`.
- `Justificacion.Crear(texto)`: falla con el error genérico `Justificacion.Requerida` si el texto es nulo, vacío o solo espacios. Guarda el texto recortado. Está en `Comun` porque la reusan las HU-22 y HU-23, cada una con su mensaje. `ServicioDeAsignacion` traduce el fallo a `Asignacion.JustificacionRequerida` ("Debe justificar la excepción de evaluador único").
- `PeriodoDeRevision(EstadoPeriodo, FechaLimite?, FechaDeCierre?)`, con `NoIniciado()`, `Abrir(fecha)`, `EstaAbierto` y `EstaCerrado`. La transición `Cerrar` la agrega la HU-19. Estados: `NoIniciado → Abierto → Cerrado`.
- `ExcepcionDeEvaluadorUnico(PostulacionId, Justificacion, UsuarioId CoordinadorId, DateTimeOffset AutorizadaEn)`.

Métodos (corrigen las firmas del DDD 07 según D-A2-02 y 17: `Result` y `ahora`, no `IReloj`):

| Método | Comportamiento |
|---|---|
| `Result RegistrarAsignacion(FechaLimite? fechaLimiteSiEsPrimera, DateTimeOffset ahora)` | Rúbrica en Borrador → `Ciclo.RubricaNoVigente` (RD-41). Periodo Cerrado → `Ciclo.PeriodoDeRevisionCerrado` (RD-55). Si el periodo está NoIniciado: sin fecha → `Ciclo.FechaLimiteRequerida`; con fecha → abre el periodo, congela la rúbrica y registra `RubricaCongelada` (RD-06, RD-47). Si el periodo está Abierto: éxito sin cambios, aunque llegue otra fecha. |
| `Result AutorizarEvaluadorUnico(PostulacionId, Justificacion, UsuarioId coordinador, DateTimeOffset ahora)` | Si ya hay excepción para esa postulación, éxito sin evento (RD-53). Si no, la agrega y registra `ExcepcionDeEvaluadorUnicoAutorizada(CicloId, ProgramaId, PostulacionId, Justificacion, CoordinadorId)`. |
| `int MinimoDeEvaluacionesPara(PostulacionId)` | 1 con excepción y 2 sin ella (RN-07). |
| `bool EsPrimeraAsignacion`, `bool RevisionAbierta` | Lecturas del periodo. |

La fecha límite llega como `DateTimeOffset?` en el comando. El handler crea `FechaLimite` solo si el periodo no está iniciado, así que una fecha pasada en una asignación posterior no da error: se ignora, según RD-47.

Las pruebas de la HU-15 (`CongelarRubricaTests`) se adaptan a la firma nueva, pasando una fecha futura. No cambia lo que comprueban.

### 2. `Evaluacion.Asignar` y `PostulanteId`
- Id tipado nuevo `PostulanteId` en `Comun`.
- `Evaluacion` gana las propiedades `PostulanteId` y `AsignadaEn`.
- Fábrica: `static Evaluacion Asignar(CicloId, ProgramaId, PostulacionId, PostulanteId, UsuarioId evaluador, FechaLimite, DateTimeOffset ahora)`. La evaluación nace Asignada y registra `EvaluadorAsignado(EvaluacionId, ProgramaId, CicloId, PostulacionId, EvaluadorId, FechaLimite, OcurridoEn)`. El evento lleva `ProgramaId`, así que la bitácora llena `programa_id` sin cambios.
- `Restaurar` (interna, solo para pruebas y carga) se amplía con `PostulanteId` y `MotivoDeAnulacion?`. Así se pueden crear evaluaciones Anuladas por conflicto mientras no exista la HU-17.

**Patrones:** Factory Method, Domain Event, Value Object.

### 3. `ServicioDeAsignacion` (servicio de dominio)
La regla toca varios agregados (comité, ciclo y evaluaciones), así que no tiene un único dueño. El servicio no usa repositorios: recibe todo ya cargado.

```
IReadOnlyList<UsuarioId> EvaluadoresDisponibles(ComiteEvaluador comite,
    IReadOnlyCollection<Evaluacion> evaluacionesDeLaPostulacion, IReadOnlySet<UsuarioId> conflictos)
    // activos − con conflicto − con cualquier evaluación de la postulación (CA-16.4, FA-4, RD-50, RD-52)

Result<IReadOnlyList<Evaluacion>> Asignar(SolicitudDeAsignacion solicitud, ComiteEvaluador comite,
    CicloDeEvaluacion ciclo, IReadOnlyCollection<Evaluacion> evaluacionesDeLaPostulacion,
    IReadOnlySet<UsuarioId> conflictos, UsuarioId coordinador, DateTimeOffset ahora)
```

`SolicitudDeAsignacion(PostulacionId, PostulanteId, IReadOnlyList<UsuarioId> elegidos, string? justificacion)`.

Orden de las reglas en `Asignar`:
1. Sin elegidos → `Asignacion.SinEvaluadores`.
2. Se quitan los repetidos de la selección y los que ya tuvieron una evaluación de la postulación (FA-6, RD-50). No es un error.
3. Algún restante no es miembro activo o tiene conflicto → `Asignacion.EvaluadorNoDisponible` con el id (RD-51).
4. Se calcula `válidas existentes + nuevas` y se compara con `ciclo.MinimoDeEvaluacionesPara`:
   - Si alcanza, no se toca la justificación.
   - Si da exactamente 1, se exige `Justificacion.Crear` y se llama a `ciclo.AutorizarEvaluadorUnico` (FA-1, FA-2, RD-53).
   - Si da 0 (todos omitidos y sin válidas), se devuelve `Asignacion.SinEvaluadores`.
   - Si no quedan evaluadores nuevos pero las existentes cubren el mínimo, es éxito sin evaluaciones nuevas (FA-6: el repetido se omite y continúa en el paso 6).
5. Se crea una `Evaluacion.Asignar` por cada restante, con la fecha límite del periodo.

Requiere que antes se haya llamado a `ciclo.RegistrarAsignacion` (periodo Abierto). Si no, devuelve `Ciclo.RubricaNoVigente`, para proteger la invariante.

**Alternativa:** poner la regla en `CicloDeEvaluacion`. Se descarta porque obligaría a cargar dentro del ciclo las evaluaciones y el comité, que son otros agregados (DDD 05, decisión 9 de 18).

### 4. Caso de uso `AsignarEvaluadores` (comando atómico)
```
AsignarEvaluadores(Guid ProgramaId, Guid CicloId, DateTimeOffset? FechaLimiteDeRevision,
                   IReadOnlyList<AsignacionSolicitada> Asignaciones)        : IComando, IRequiereProgramaACargo
AsignacionSolicitada(Guid PostulacionId, IReadOnlyList<Guid> EvaluadorIds, string? Justificacion)
→ Result<AsignacionRealizadaDto(FechaLimiteDeRevision, IReadOnlyList<EvaluacionAsignadaDto>)>
```

**Validador (forma, 400):** programa, ciclo y al menos una asignación; `PostulacionId` no vacío y sin repetir en el lote; justificación de 1000 caracteres como máximo.

**Handler** (solo orquesta; ningún `if` de negocio):
1. `ICatalogoDeCiclos.ObtenerDelPrograma` (RD-46). Si falla → `Ciclo.NoEncontrado` (404).
2. `ICicloDeEvaluacionRepository.Obtener`. Si es null, la rúbrica nunca se guardó → `Ciclo.RubricaNoVigente`. Para reutilizar el agregado, el ciclo se abre en memoria y se llama a `RegistrarAsignacion`, sin guardarlo.
3. `ICatalogoDePostulaciones.ObtenerEnEvaluacion(cicloId)`. Una postulación del lote que no esté → `Asignacion.PostulacionNoEnEvaluacion` (422, RD-48).
4. Comité del programa: si no hay comité, ningún evaluador está disponible → `EvaluadorNoDisponible`.
5. `IEvaluacionRepository.ObtenerDeLasPostulaciones(ids)` y `MiembrosConConflictoCon(postulanteId, cicloId)` por cada postulante distinto.
6. `FechaLimite.Crear` (solo si `ciclo.EsPrimeraAsignacion`), luego `ciclo.RegistrarAsignacion` y luego `ServicioDeAsignacion.Asignar` por cada postulación. Si una falla, el handler devuelve su `Error` con la postulación en el mensaje.
7. `IEvaluacionRepository.Agregar` por cada evaluación nueva.

**Atomicidad (RD-49):**
- Si el handler devuelve un fallo, `TransaccionBehavior` no confirma. Los cambios en memoria del ciclo y las evaluaciones creadas nunca se guardan.
- Si todo sale bien, una sola transacción guarda el ciclo, las N evaluaciones, la bitácora y el outbox.
- Esto modifica una raíz (el ciclo) y **crea** otras (las evaluaciones). Se acepta porque la HU exige que el lote sea atómico y porque las evaluaciones nuevas no compiten con nadie.

### 5. Consultas (CQRS)
- **`ObtenerBandejaDeAsignacion(programaId, cicloId)`:**
  - Datos que devuelve: `BandejaDeAsignacionDto(EstadoRubrica, EsPrimeraAsignacion, FechaLimiteDeRevision?, RevisionCerrada, Postulaciones[])`.
  - Cada postulación: `PostulacionId`, `PostulanteId`, `NombreDelPostulante`, `RecibidaEn`, `Validas`, `Anuladas`, `Minimo`, `TieneExcepcion`, `RequiereReasignacion`.
  - Junta la lista de postulaciones del puerto con los conteos de `ILecturaDeAsignaciones`, que hace un `GROUP BY` sobre `evaluacion` y lee las excepciones.
  - `RequiereReasignacion = Anuladas > 0 && Validas < Minimo` (RD-54).
  - El orden es "Requiere reasignación" primero y después por fecha de recepción.
- **`ObtenerEvaluadoresDisponibles(programaId, cicloId, postulacionId)`:**
  - Datos que devuelve: `EvaluadoresDisponiblesDto(Evaluadores[{UsuarioId, Nombre, Tipo}], Mensaje?)`.
  - Usa `ServicioDeAsignacion.EvaluadoresDisponibles`, el mismo código que valida el comando, para que la UI y el servidor no diverjan.
  - Si la lista queda vacía, el mensaje de FA-4 es "No hay evaluadores disponibles: incorpore un miembro al comité o autorice la excepción de evaluador único".
- **`ILecturaDeEvaluaciones.QueRequierenReasignacion`** (bandeja de la HU-14): excluye las Anuladas cuya postulación ya tiene válidas ≥ mínimo (RD-54, requisito MODIFIED).

### 6. Postulaciones del Área 1 por un puerto anticorrupción
Puerto de salida (Application):

`ICatalogoDePostulaciones.ObtenerEnEvaluacion(CicloId, ct) → IReadOnlyList<PostulacionEnEvaluacion>`

`PostulacionEnEvaluacion(PostulacionId, PostulanteId, CicloId, ProgramaId, string NombreDelPostulante, DateTimeOffset RecibidaEn)`

Adaptadores (Infrastructure), con el mismo patrón que `CatalogoDeCiclos`:
- **`CatalogoDePostulacionesHttp`:** `GET {AREA1_POSTULACIONES_URL}/ciclos/{cicloId}/postulaciones?estado=EnEvaluacion`. Traduce la respuesta al modelo local y descarta las de otro ciclo.
- **`CatalogoDePostulacionesSimulado`:** usa `CatalogoDePostulaciones:UsarSimulado` y la sección `CatalogoDePostulacionesSimulado:Postulaciones`. `Program.cs` lo rechaza fuera de `Development` (D-A2-08). Sin URL y sin simulado, el servicio no arranca.

**Alternativa:** proyección local alimentada por `PostulacionEnEvaluacion` (DDD 03 y 13). Se pospone porque el transporte entre microservicios no está acordado, y porque una proyección tendría que reaccionar también a retiros y rechazos. Si se adopta después, solo cambia el adaptador. Queda registrada en 18 como supuesto.

**Patrones:** Adapter / Anti-Corruption Layer.

### 7. API y autorización
Nuevo `AsignacionController` en `/api/evaluacion/programas/{programaId}/ciclos/{cicloId}/asignaciones`:

| Método y ruta | Caso de uso | Autorización |
|---|---|---|
| `GET` | consulta `ObtenerBandejaDeAsignacion` | `CoordinadorDelPrograma` (rol `Coordinador` + `amr` con `otp`) + alcance del programa |
| `GET /postulaciones/{postulacionId}/evaluadores-disponibles` | consulta `ObtenerEvaluadoresDisponibles` | ídem |
| `POST` `{ fechaLimiteDeRevision?, asignaciones: [{ postulacionId, evaluadorIds, justificacion? }] }` | comando `AsignarEvaluadores` | ídem |

- La política se aplica en el controlador. El alcance lo verifica `AlcanceDelProgramaBehavior` (`IRequiereProgramaACargo`).
- Un Miembro del comité, un Administrador financiero, un Coordinador sin 2FA o un Coordinador de otro programa reciben `403`.
- Errores mediante `ResultadoHttp`:
  - `Ciclo.NoEncontrado` → 404.
  - `Asignacion.*`, `Ciclo.RubricaNoVigente`, `Ciclo.FechaLimiteRequerida`, `Ciclo.FechaLimiteNoFutura` y `Ciclo.PeriodoDeRevisionCerrado` → 422.
  - Forma inválida → 400.
  - Concurrencia → 409.

### 8. Persistencia, concurrencia y bitácora
Migración aditiva `Hu16AsignacionDeEvaluadores`:
- **`ciclo_de_evaluacion`:** + `estado_periodo` (texto, por defecto `NoIniciado`), `fecha_limite_revision` (`timestamptz` null) y `fecha_de_cierre_revision` (null). `PeriodoDeRevision` se mapea como owned 1:1 en la misma tabla.
- **Tabla `excepcion_evaluador_unico`:** owned 1:N del ciclo. PK (`ciclo_id`, `postulacion_id`), `justificacion` (1000), `coordinador_id`, `autorizada_en`.
- **`evaluacion`:** + `postulante_id` (uuid, por defecto `00000000-…` para las filas previas de prueba) y `asignada_en` (null).
  - **Índice único** (`postulacion_id`, `evaluador_id`) (RD-50).
  - Índice (`ciclo_id`, `postulante_id`) para buscar conflictos.

**Concurrencia:**
- Dos Coordinadores asignando el mismo par a la vez: el índice único rechaza el segundo `INSERT`. `UnidadDeTrabajo` traduce la violación única de Postgres (`23505`) a `ConflictoDeConcurrenciaException` y, de ahí, a 409.
- La primera asignación modifica el `CicloDeEvaluacion`. Si se cruza con una modificación de la rúbrica, `xmin` decide quién gana (`15-consistencia-y-concurrencia.md`). Dos primeras asignaciones simultáneas: gana una y la otra reintenta y encuentra el periodo Abierto.

**Repositorio** `IEvaluacionRepository` (métodos del negocio, sin `IQueryable`):
- `ObtenerDeLasPostulaciones(IReadOnlyCollection<PostulacionId>)`
- `MiembrosConConflictoCon(PostulanteId, CicloId)`: evaluadores con evaluación Anulada por `Conflicto` del postulante en el ciclo (RD-52).
- `Agregar(Evaluacion)`

**Bitácora y outbox:** sin cambios en el mecanismo. `EvaluadorAsignado` y `ExcepcionDeEvaluadorUnicoAutorizada` quedan en `bitacora` (actor del JWT) y en `outbox`. El despachador los publica al Área 6, que notifica y agrupa. No hay manejador local.

## Risks / Trade-offs

- **[El Área 1 aún no expone las postulaciones]** → El puerto aísla el contrato y el adaptador simulado permite desarrollar y probar. Hay que acordar `GET /ciclos/{id}/postulaciones?estado=EnEvaluacion` con el Área 1.
- **[Cada asignación consulta el Área 1 por HTTP]** → Es una llamada por operación y siempre trae el estado actual (una postulación retirada no se asigna). Si la latencia molesta, se cambia a la proyección local (decisión 6).
- **[Notificación por evaluación y no agrupada]** → Se publica un evento por evaluación, con la fecha límite. El Área 6 puede agruparlos por `EvaluadorId` y correlación. Se documenta en 13.
- **[Conflictos solo desde evaluaciones Anuladas por conflicto]** → Hasta la HU-17 no se producen en producción. Las pruebas los simulan con `Restaurar`. La HU-17 solo tiene que generar ese estado, y la consulta no cambia.
- **[El índice único impide reasignar a un miembro reactivado]** → Es la decisión acordada (RD-50: cuenta cualquier evaluación). Si el negocio la cambia, se reemplaza el índice por uno filtrado.
- **[Transacción que modifica una raíz y crea varias]** → Se acepta por RD-49 (decisión 4). No hay contención real sobre las evaluaciones nuevas.

## Migration Plan

- Migración aditiva `Hu16AsignacionDeEvaluadores`: tres columnas en `ciclo_de_evaluacion`, una tabla nueva, dos columnas y dos índices en `evaluacion`. Las filas existentes quedan con periodo `NoIniciado` y `postulante_id` vacío; en `develop` solo hay datos de prueba.
- **Rollback:** revertir la migración. Ninguna otra HU depende todavía de estas columnas.
- **Configuración:** agregar `AREA1_POSTULACIONES_URL` a `.env.example` sin valor. En `appsettings.Development.json`, `CatalogoDePostulaciones:UsarSimulado=true` con postulaciones de ejemplo.

## Open Questions

- Forma exacta del endpoint de postulaciones del Área 1 (ruta, nombres de campos y si incluye el nombre del postulante). Solo afecta a `CatalogoDePostulacionesHttp`.
- Si el Área 6 prefiere un único evento agrupado por evaluador para la notificación. Solo agregaría un evento de integración, sin cambiar el dominio.
