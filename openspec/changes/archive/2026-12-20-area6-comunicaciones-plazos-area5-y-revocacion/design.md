## Context

Este change cierra las **Tareas `3.2` y `3.3`** y las **notificaciones del Área 5** en `Ascenso.Comunicaciones` (Área 6A) conforme a `docs/acuerdos/contratos-interareas-areas6-7.md` (§2.2, §2.3 y §2.5), `openspec/specs/recordatorios/spec.md` (CA-63.4, CA-63.5, "Renovación ya solicitada") y los eventos reales de `src/GestionDeBecas`:

- `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` (aperturas congeladas con emisor Área 3 `Programas`).
- `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`, `RenovacionSolicitada`, `RenovacionAprobada`, `ReservaDePresupuestoRechazada`.
- `BecaOtorgada`, `BecaActivada`, `BecaRenovada`, `BecaReactivada`, `BecaSuspendida`, `BecaRevocada` y `BecaConcluida`.

## Goals / Non-Goals

**Goals:**
- Mantener una proyección local autónoma de becas vigentes (`beca_vigente_para_plazos`) sin consultar bases de datos de otras áreas.
- Abrir, reprogramar (sin reabrir cumplidos) y cumplir plazos `ReporteAcademico` (CA-63.4, CA-63.5) y `VentanaDeRenovacion` ("Renovación ya solicitada").
- Anular todos los plazos pendientes del becario ante `BecaRevocada` y `BecaConcluida` sin afectar a otros becarios ni plazos del comité.
- Agregar las 6 notificaciones del Área 5 sin exponer `promedio`.

**Non-Goals:**
- No tocar `src/GestionDeBecas`, `src/Programas`, `src/Reporteria` ni `docker-compose.yml`.
- No implementar SMS, feriados ni Firebase Storage (Change `08`).
- No añadir `Moq` ni secretos.

## Decisions

### D1 — Proyección local de becas vigentes (`beca_vigente_para_plazos`)

`PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` operan a nivel de programa (o global cuando se omite `programaId` en `PeriodoDeReporteAbierto`) y no listan `becaId`/`becarioId`. Por aislamiento DDD, Comunicaciones proyecta sus propias becas vigentes:

- Entidad `BecaVigenteParaPlazos` en tabla `comunicaciones.beca_vigente_para_plazos`: `BecaId` (PK), `BecarioId`, `ProgramaId`, `Vigente` (`bool`), índice en `(Vigente, ProgramaId)`.
- Puerto `IBecasVigentesParaPlazos` en `PuertosDeRecordatorios.cs`:
  - `Task<IReadOnlyList<BecaVigente>> VigentesAsync(Guid? programaId, CancellationToken ct = default);`
  - `public sealed record BecaVigente(Guid BecaId, Guid BecarioId, Guid ProgramaId);`
- Manejador `ProyeccionDeBecasParaPlazos : IManejadorDeEventoRecibido` registrado en `DependencyInjection.AgregarRecordatorios` **antes** que `AplicarPlazosAlRecibirEvento`:
  - Upsert con `Vigente = true` ante `OfertaAceptada`, `BecaOtorgada`, `BecaActivada`, `BecaRenovada`, `BecaReactivada` y `BecaSuspendida` (según §2.2.1, una beca `Suspendida` también puede requerir seguimiento hasta revocarse/concluirse).
  - Si ya existe la fila, marca `Vigente = false` ante `BecaRevocada` y `BecaConcluida` (idempotente).

### D2 — Identidad determinística, fecha inclusiva 23:59 y código de periodo (CA-63.4 / CA-63.5)

- **Referencias determinísticas en `CatalogoDePlazos`:**
  - `ReferenciaDeReporteAcademico(Guid becaId, Guid periodoAcademicoId)` = SHA-256(`"reporte-academico|{becaId:N}|{periodoAcademicoId:N}"`)[0..16].
  - `ReferenciaDeVentanaDeRenovacion(Guid becaId, Guid periodoAcademicoId)` = SHA-256(`"ventana-renovacion|{becaId:N}|{periodoAcademicoId:N}"`)[0..16].
- **Fecha inclusiva `YYYY-MM-DD`:** añadir `DateTimeOffset FinDelDiaLocal(DateOnly fecha)` en `IHorarioDeLaFundacion` (implementado en `HorarioDeLaFundacion` usando `fecha.ToDateTime(new TimeOnly(23, 59))` en `_zona` convertido a UTC).
  - Cuando `fechaLimiteDeEntrega` viene como solo fecha (`YYYY-MM-DD`, 10 caracteres sin `T`), se guarda en `FechaSoloDia` de `AccionSobrePlazo` y `ManejadoresDeRecordatorios` la resuelve mediante `_horario.FinDelDiaLocal(...)`.
  - Cuando ya trae hora/desfase ISO-8601 (p. ej. `hasta` de `VentanaDeRenovacionAbierta`), se usa directamente en UTC.
- **Código de periodo en `Plazo`:** añadir propiedad opcional `public string? Periodo { get; private set; }` en `Plazo` (parámetro opcional `string? periodo = null` en `Plazo.Abrir`, columna `periodo varchar(20)` nullable).
  - `ContenidoDeRecordatorios.Para` usa `"El plazo para entregar su reporte académico {periodo}"` (cumpliendo CA-63.4: `"Reporte académico 2027-1"`) y `"La ventana para solicitar la renovación de su beca ({periodo}) cierra"` cuando `Periodo` está informado; si es `null`, conserva el texto actual.
- **No reabrir plazos ya cumplidos:** añadir `Task<bool> ExisteCumplidoAsync(TipoDePlazo tipo, Guid referenciaId, CancellationToken ct = default)` en `IPlazosRepository`. En `OperacionSobrePlazo.AbrirParaBecasVigentes`, para cada beca:
  - Si existe un plazo `Pendiente` para `(tipo, referenciaId)`: `Reprogramar(fechaLimite, ahora)` (sin crear otro).
  - Si existe un plazo `Cumplido` (`ExisteCumplidoAsync` es `true`): se omite (no se reabre).
  - Si no existe: `Plazo.Abrir(..., periodo)`.
- **Validación de aperturas:**
  - `PeriodoDeReporteAbierto`: `periodoAcademicoId`, `periodo` y `fechaLimiteDeEntrega` obligatorios. Si `programaId` está presente con valor `Guid.Empty`, lanzar `FormatException` (§2.2.1 → `Validacion.*`); si falta o es `null`, apertura global (`ProgramaIdOpcional = null`). Si opcionalmente trae `becaId` y `becarioId`, abre directamente para esa beca; si no, consulta `IBecasVigentesParaPlazos.VigentesAsync(programaId, ct)`.
  - `VentanaDeRenovacionAbierta`: `programaId`, `periodoAcademicoId`, `periodo` y `hasta` obligatorios. Abre/reprograma `VentanaDeRenovacion` para cada beca vigente de ese `programaId` (o de `becaId`+`becarioId` si opcionalmente vienen en el evento).
- **Cumplimiento:**
  - `ReporteAcademicoRecibido`, `ReporteAcademicoTardio` y `ReporteAcademicoCertificadoPorUniversidad` cumplen `(ReporteAcademico, ReferenciaDeReporteAcademico(becaId, periodoAcademicoId))` (CA-63.5).
  - `RenovacionSolicitada` cumple `(VentanaDeRenovacion, ReferenciaDeVentanaDeRenovacion(becaId, periodoAcademicoId))`.

### D3 — Anulación de plazos del becario ante `BecaRevocada` y `BecaConcluida` (Tarea 3.3)

- Añadir `OperacionSobrePlazo.AnularPorBecario` en `CatalogoDePlazos` para `"BecaRevocada"` y `"BecaConcluida"`, leyendo `becarioId` obligatorio y `programaId` opcional (para no romper pruebas existentes como `NotificacionesDeHitosTests` que omiten `programaId` en `BecaRevocada`).
- Añadir `Task<IReadOnlyList<Plazo>> PendientesDelBecarioAsync(Guid becarioId, Guid? programaId = null, CancellationToken ct = default)` en `IPlazosRepository` / `PlazosRepository` (combinando `.Local` y BD, filtrando `Estado == Pendiente && TipoDeResponsable == TipoDeDestinatario.Becario && ResponsableId == becarioId` y `programaId == null || ProgramaId == programaId`).
- No toca plazos de otros becarios, ni plazos `RevisionDelComite`, ni plazos de postulantes.

### D4 — Seis notificaciones del Área 5 en `CatalogoDeNotificaciones.cs` (§2.5, SIN `promedio`)

1. **`ReporteAcademicoRecibido`:** a `DestinatarioSolicitado.Becario(e.Id("becarioId"))`, título `"Reporte académico recibido"`, confirma recepción del periodo `e.Texto("periodo")`, acción `null`, enlace `$"/becas/{e.Id("becaId")}/seguimiento"`. Nunca incluye `promedio`.
2. **`ReporteAcademicoTardio`:** a `ResponsableDeBeca(e)` (`Usuario(coordinadorId)` o `CoordinadorDe(programaId)`), título `"Reporte académico entregado fuera de plazo"`, alerta entrega tardía del periodo `e.Texto("periodo")`, acción `"Revise el seguimiento académico de la beca"`, enlace `$"/becas/{e.Id("becaId")}/seguimiento"`. Nunca incluye `promedio`.
3. **`ReporteAcademicoCertificadoPorUniversidad`:** a `DestinatarioSolicitado.Becario(e.Id("becarioId"))`, título `"Reporte académico certificado por la universidad"`, confirma certificación del periodo `e.Texto("periodo")`; si `e.Textos("pendientes")` tiene elementos, los lista con acción `"Revise las condiciones pendientes de su seguimiento académico"`, si está vacío acción `null`; enlace `$"/becas/{e.Id("becaId")}/seguimiento"`. Nunca incluye `promedio`.
4. **`RenovacionSolicitada`:**
   - Al `Becario(becarioId)` si `!e.Tiene("avisarBecario") || e.Booleano("avisarBecario")`.
   - Al coordinador (`ResponsableDeBeca(e)`) si `!e.Tiene("avisarCoordinador") || e.Booleano("avisarCoordinador")`.
   - A `DestinatarioSolicitado.ConRol("Direccion")` si `e.Booleano("informarADireccion")`.
   - Título `"Renovación de beca solicitada"`, enlace `$"/becas/{e.Id("becaId")}/renovacion"`.
5. **`RenovacionAprobada`:** a `DestinatarioSolicitado.Becario(e.Id("becarioId"))`, título `"Renovación de beca aprobada"`, confirma aprobación del periodo `e.Texto("periodo")`, acción `null`, enlace `$"/becas/{e.Id("becaId")}"`.
6. **`ReservaDePresupuestoRechazada`:** a `ResponsableDeBeca(e)`, título `"Reserva de presupuesto rechazada"`, informa `e.Texto("motivo")` para la renovación del periodo `e.Texto("periodo")`, acción `"Revise la disponibilidad presupuestaria con la Dirección"`, enlace `$"/becas/{e.Id("becaId")}/renovacion"`.

`PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` **NO** se registran en `CatalogoDeNotificaciones` (§2.5).

### D5 — Migración EF Core aditiva `Hu63PlazosArea5YRevocacion`

- Columna `periodo` (`character varying(20)`, nullable) en `comunicaciones.plazo`.
- Tabla `comunicaciones.beca_vigente_para_plazos` (`beca_id` uuid PK, `becario_id` uuid, `programa_id` uuid, `vigente` boolean, índice `(vigente, programa_id)`).
- Actualizar `ComunicacionesDbContextModelSnapshot.cs`.

## Risks / Trade-offs

- **Orden de manejadores en `ProcesadorDeEventosRecibidos`:** `ProyeccionDeBecasParaPlazos` debe registrarse **antes** de `AplicarPlazosAlRecibirEvento` para que, ante `BecaRevocada`/`BecaConcluida`, la beca quede marcada como no vigente de inmediato.
- **Compatibilidad de mocks/pruebas existentes:** `IBecasVigentesParaPlazos? becasVigentes = null` como parámetro opcional al final del constructor de `ManejadoresDeRecordatorios` evita romper constructores existentes; `FinDelDiaLocal` puede tener implementación por defecto en `IHorarioDeLaFundacion` o configurarse en los sustitutos nuevos.
- **`BecaRevocada` sin `programaId` en `NotificacionesDeHitosTests`:** aceptar `programaId` opcional en `AnularPorBecario` mantiene compatibilidad total con las pruebas previas.
