# Design — HU-25: Cerrar la lista de espera y pasar a Rechazada

## Context

Ver motivación y trazabilidad en [proposal.md](proposal.md).  
El esquema de PostgreSQL creado en HU-24 (`lista_de_espera` y `entrada_de_lista_de_espera`) ya cuenta con `esta_cerrada`, `cerrada_en`, `estado` (`varchar(20)`), token optimista `xmin` y el índice compuesto `ix_lista_de_espera_esta_cerrada_vigencia_hasta`, pensado para consultar listas abiertas vencidas sin migraciones destructivas ni columnas nuevas.

Este diseño aplica las decisiones transversales `D-A2-01` a `D-A2-10` de [docs/ddd/area-2/18-decisiones-y-supuestos.md](../../../docs/ddd/area-2/18-decisiones-y-supuestos.md) y extiende el modelo de `ListaDeEspera` para ejecutar el cierre automático mediante Hangfire como actor `Sistema`.

## Goals / Non-Goals

**Goals:**
- Alinear `VigenciaDeListaDeEspera.Vencio(hoy)` con `CA-25.1` (`hoy >= Hasta`), de manera uniforme entre HU-24 y HU-25 (`RD-105`).
- Cerrar listas vencidas en dominio (`ListaDeEspera.Cerrar`), pasando únicamente las entradas pendientes (`EnEspera` y `Propuesta`) a `Rechazada` y dejando intactas las `Llamada` (`CA-25.3`, `FA-2`).
- Emitir en la misma transacción `ListaDeEsperaCerrada` y `PostulacionRechazada` (evolucionado de forma retrocompatible con HU-20) hacia bitácora y outbox con actor `Sistema` (`RN-03`, `RN-26`, `CA-25.2`, `RD-109`).
- Garantizar cierre por ciclo atómico, serializado con `FOR UPDATE` sobre `CicloDeEvaluacion` e idempotente ante interrupciones o concurrencia (`FA-3`, `RD-110`, `RD-111`).
- Exponer las entradas `Rechazadas` en `ListaDeEsperaDto` de forma aditiva para consulta del Coordinador (`RD-112`).

**Non-Goals:**
- Modificar directamente la tabla o el agregado `Postulacion` del Área 1 (`RN-26`: Postulaciones reacciona consumiendo `PostulacionRechazada` vía outbox).
- Exponer nuevos endpoints HTTP para disparar manualmente el cierre (solo proceso programado Hangfire, `RD-111`).
- Crear nuevas migraciones EF Core si no hay cambios de esquema físico.

## Decisions

### 1. Frontera unificada de vencimiento (`RD-105` actualizada)
- **Decisión:** `VigenciaDeListaDeEspera.Vencio(DateOnly hoy) => hoy >= Hasta` en `Ascenso.Evaluacion.Domain/Rankings/ValoresDelRanking.cs`.
- **Motivo:** `CA-25.1` exige que al llegar la fecha de vigencia (`2027-01-15`) la lista se cierre y pase a `Rechazada`, coincidiendo con `02-lenguaje-ubicuo.md` ("fecha en la que la lista se cierra"). Usar la misma regla en `ProponerSiguiente`, `ObtenerListaDeEspera` y `Cerrar` impide proponer el mismo día en que vence.
- **Alternativa descartada:** mantener `hoy > Hasta` y cerrar solo al día siguiente. Se descartó porque contradice el texto explícito de `CA-25.1` y dejaría un día de ambigüedad entre vigencia y cierre.
- **Impacto:** requiere actualizar el caso de prueba de frontera de vigencia en HU-24 si asumía que el día `Hasta` aún estaba vigente (`ListaDeEsperaApiTests.FA_3` ya usaba `CURRENT_DATE - 1`, por lo que sigue verde; verificar si algún unit/integration test usaba `Vigencia.Hasta` exacto).

### 2. Evolución retrocompatible de `PostulacionRechazada` y nuevo `ListaDeEsperaCerrada` (`RD-108`, `RD-109`)
- **Decisión:**
  - `SerializadorDeEventos` indexa eventos por `Type.Name` sin namespace. Ya existe `PostulacionRechazada` en `Ascenso.Evaluacion.Domain.Rankings` (HU-20). En lugar de duplicar el nombre (lo cual rompería `SerializadorDeEventos`), se evoluciona `PostulacionRechazada` de forma retrocompatible:
    ```csharp
    public sealed record PostulacionRechazada(
        CicloId CicloId,
        ProgramaId ProgramaId,
        PostulacionId PostulacionId,
        PostulanteId PostulanteId,
        decimal PuntajeConsolidado,
        decimal? PuntajeMinimo,
        DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn)
    {
        private readonly string _motivo = MotivoPorPuntajeMinimo;
        public string Motivo
        {
            get => _motivo;
            init => _motivo = string.IsNullOrWhiteSpace(value) ? MotivoPorPuntajeMinimo : value;
        }
    }
    ```
    con constante pública `MotivoPorPuntajeMinimo = "Puntaje consolidado por debajo del puntaje mínimo de aprobación"` y, en `ListaDeEspera`, `MotivoDeRechazoPorCierre = "No otorgada por falta de cupo o presupuesto"`.
  - Nuevo evento `ListaDeEsperaCerrada(CicloId CicloId, ProgramaId ProgramaId, DateOnly VigenciaHasta, int CantidadDeRechazadas, IReadOnlyList<PostulacionId> PostulacionesRechazadas, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn)` en `Ascenso.Evaluacion.Domain.ListasDeEspera`.
  - En `ListaDeEspera.Cerrar(DateTimeOffset ahora)`:
    1. Si `EstaCerrada` → retorna lista vacía sin emitir eventos (idempotencia `FA-3`).
    2. Si `!Vigencia.Vencio(DateOnly.FromDateTime(ahora.UtcDateTime))` → retorna `ListaDeEsperaErrors.AunVigente`.
    3. Marca `EstaCerrada = true`, `CerradaEn = ahora`.
    4. Identifica entradas con `Estado != EstadoDeEntradaEnListaDeEspera.Llamada` (cubre tanto `EnEspera` como `Propuesta` sin oferta emitida); cada una pasa a `EstadoDeEntradaEnListaDeEspera.Rechazada` (`MarcarRechazada()`).
    5. Registra `ListaDeEsperaCerrada` (`CantidadDeRechazadas = rechazadas.Count`) y un `PostulacionRechazada` (`PuntajeMinimo: null`, `Motivo = MotivoDeRechazoPorCierre`) por cada entrada rechazada.
- **Alternativa descartada:** crear un segundo evento `PostulacionRechazadaPorCierreDeListaDeEspera` o delegar el registro de `PostulacionRechazada` solo al Área 1. Descartada porque la HU-25 exige explícitamente `Bitácora: ListaDeEsperaCerrada, PostulacionRechazada (motivo, actor: Sistema)` y porque el patrón de evolución aditiva con getter/init ya fue validado en `RankingConsolidado` (`RD-89`).

### 3. Ejecución programada por ciclo, concurrencia y reanudación (`RD-110`, `RD-111`)
- **Decisión:**
  - Agregar en `IListaDeEsperaRepository`: `Task<IReadOnlyList<CicloId>> ObtenerCiclosConListaVencidaSinCerrar(DateOnly hoy, CancellationToken ct = default)` implementado con `AsNoTracking()` filtrando `!l.EstaCerrada && l.Vigencia <= VigenciaHasta(hoy)` (aprovechando el índice `ix_lista_de_espera_esta_cerrada_vigencia_hasta`).
  - Comando MediatR atómico por ciclo: `CerrarListaDeEsperaVencida(Guid CicloId) : IRequest<Result<ResultadoDeCierreDeListaDto>>, IComando`.
    - El handler toma `ICicloDeEvaluacionRepository.ObtenerParaModificar(cicloId, ct)` (`SELECT 1 ... FOR UPDATE` sobre `ciclo_de_evaluacion`), garantizando exclusión mutua con `ProponerSiguienteAlLiberarseCupo` y `RetirarDeListaDeEsperaAlEmitirOferta` (misma estrategia `RD-106`, más `xmin` en `ListaDeEspera` como respaldo).
    - Carga la `ListaDeEspera` del ciclo y llama `lista.Cerrar(_reloj.Ahora)`. Si ya estaba cerrada (p. ej. por otra instancia), retorna resultado idempotente con `YaCerrada = true, Rechazadas = 0`.
    - `TransaccionBehavior` confirma la lista cerrada, bitácora (actor `Sistema`) y mensajes outbox en la misma transacción.
  - Orquestación del proceso programado: `CerrarListasDeEsperaVencidas` / `TrabajoCerrarListasDeEsperaVencidas` (`Id = "evaluacion-cerrar-listas-espera-vencidas"`, `[DisableConcurrentExecution(timeoutInSeconds: 120)]`, `[AutomaticRetry(Attempts = 0)]`, registrado con `Cron.Hourly()` en `DependencyInjection.cs`).
    - Por cada `CicloId` vencido devuelto por `ObtenerCiclosConListaVencidaSinCerrar`, crea un **scope DI propio**, establece `ContextoDeEjecucion.EstablecerSistema(Guid.NewGuid().ToString("N"))` y envía `CerrarListaDeEsperaVencida(cicloId)`.
    - Así, cada ciclo se confirma en su propia transacción: si el proceso cae a mitad de ejecución (`FA-3`), los ciclos ya cerrados quedan persistidos con su bitácora y outbox, y al reanudarse `ObtenerCiclosConListaVencidaSinCerrar` solo devuelve los ciclos que siguen con `esta_cerrada = false`. El outbox (`DespachadorDeOutbox`) marca `ProcesadoEn` individualmente por evento, evitando repetir notificaciones ya enviadas.
- **Alternativa descartada:** cerrar todas las listas vencidas en una sola transacción gigante o exponer un endpoint HTTP. Una sola transacción bloquearía todos los ciclos a la vez y un fallo en el último revertiría los ya procesados; un endpoint HTTP no forma parte del disparador de la HU (actor único `Sistema`).

### 4. Proyección de lectura CQRS y seguridad (`RD-112`)
- **Decisión:**
  - `ListaDeEsperaDto` suma la propiedad `IReadOnlyList<EntradaDeListaDeEsperaDto> Rechazadas` (aditiva al final del record).
  - `LecturaDeListaDeEspera.Obtener` (`AsNoTracking`) clasifica:
    - `Entradas`: `Estado == EnEspera || Estado == Propuesta` (pendientes activas; queda vacío tras `Cerrar`).
    - `Llamadas`: `Estado == Llamada`.
    - `Rechazadas`: `Estado == Rechazada`.
  - No cambian las políticas HTTP de `ListaDeEsperaController`: `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/lista-de-espera` sigue protegido por `PoliticaCoordinadorDelPrograma` (JWT + rol `Coordinador` + `amr: otp` + alcance por programa).

## Risks / Trade-offs

- **Consistencia entre `CicloDeEvaluacion` y `ListaDeEspera`:** tomar `FOR UPDATE` sobre `ciclo_de_evaluacion` antes de cargar `lista_de_espera` usa exactamente el mismo orden de bloqueo que `ProponerSiguienteAlLiberarseCupo` y `RetirarDeListaDeEsperaAlEmitirOferta`, eliminando interbloqueos (deadlocks).
- **Retardo horario de Hangfire (`Cron.Hourly()`):** un ciclo cuyo día de vigencia comienza a las `00:00 UTC` puede ser cerrado en la siguiente corrida horaria. La invariante de dominio (`ProponerSiguiente` con `Vigencia.Vencio(hoy)`) impide cualquier propuesta desde el inicio del día de vigencia, evitando asignaciones indebidas en esa ventana.
- **Retrocompatibilidad JSON de `PostulacionRechazada`:** al conservar el nombre de tipo `PostulacionRechazada` y usar `decimal? PuntajeMinimo` + `Motivo` con default en `init`, los registros históricos de bitácora/outbox de HU-20 se siguen deserializando sin errores.
- **Migración EF Core:** `EntradaDeListaDeEspera.Estado` ya se mapea como `varchar(20)` (suficiente para `"Rechazada"`, 9 caracteres) y `esta_cerrada`/`cerrada_en` ya existen en `lista_de_espera`; al cerrar no se añaden columnas nuevas. Durante la fase de implementación se comprobará que `dotnet ef migrations has-pending-model-changes` dé vacío.
