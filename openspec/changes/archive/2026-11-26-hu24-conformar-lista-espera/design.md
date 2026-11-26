# Design: HU-24 Conformar y usar la lista de espera

## Context

Ver `proposal.md` (motivación y alcance) y `specs/evaluacion/spec.md` (requisitos observables y `RD-102` a `RD-107`). La base existente en `src/Evaluacion` y en el modelo DDD condiciona estas decisiones:

- `Ranking.Emitir` ya transiciona el ranking a `EstadoRanking.Emitido`, fija `VigenciaListaDeEspera`, calcula `Seleccionadas`, `ParaListaDeEspera` (ya ordenado por `Posicion`) y `BajoPuntajeMinimo`, y registra `RankingEmitido` y `PostulacionRechazada` (`src/Evaluacion/Ascenso.Evaluacion.Domain/Rankings/Ranking.cs:541-600`; `src/Evaluacion/Ascenso.Evaluacion.Application/Rankings/Emitir/EmitirRanking.cs:62-82`).
- Actualmente **no existe** el agregado `ListaDeEspera`, su repositorio ni sus tablas en `EvaluacionDbContext`; todo el diseño previo vive en `docs/ddd/area-2/10-agregado-lista-de-espera.md`.
- La infraestructura ya cuenta con:
  - `IRegistroDeEventosProcesados` y la tabla `eventos_procesados` (PK `EventoId, Manejador`, `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Persistencia/Repositorios.cs:174-196`) probados en `AnularEvaluacionesDelMiembroDesactivado` (`src/Evaluacion/Ascenso.Evaluacion.Application/Evaluaciones/AnularPorDesactivacion/AnularEvaluacionesDelMiembroDesactivado.cs`).
  - `UnidadDeTrabajo` + `TransaccionBehavior` + `DespachadorDeOutbox` (atomicidad de agregado + `bitacora` + `outbox`, `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Mensajeria/DespachadorDeOutbox.cs`).
  - Serializador automático por reflexión (`SerializadorDeEventos`) e implementación `IManejadorDeEvento<T>` descubierta por DI.
- El transporte definitivo entre microservicios (bus vs. HTTP) está pendiente de acuerdo del equipo (`docs/ddd/area-2/18-decisiones-y-supuestos.md:102`), mientras Área 3/4 aún no existen en `src/`.

Restricciones: DDD + Hexagonal, dominio sin infraestructura, CQRS, TDD, microservicio `Ascenso.Evaluacion`, EF Core/PostgreSQL, JWT Keycloak con rol y `amr: otp`, bitácora y outbox transaccionales, sin autoasignación de becas (`D-06`), sin modificar el estado `En evaluación` de las postulaciones en Postulaciones (`RN-26`, `CA-24.2`), y sin implementar `Ascenso.Comunicaciones`.

## Goals / Non-Goals

**Goals:**

- Implementar el agregado `ListaDeEspera` con `EntradaDeListaDeEspera` (`EnEspera`, `Propuesta`, `Llamada`), invariantes de orden relativo, vigencia, búsqueda del primer elegible que cabe en presupuesto (`CA-24.4`) y eventos de dominio completos.
- Conformar `ListaDeEspera` de forma atómica dentro de `EmitirRankingHandler` (`RD-102`) para consistencia inmediata de lectura y bitácora/outbox.
- Exponer `GET /lista-de-espera` para el Coordinador responsable (`FA-4`) y manejadores idempotentes + endpoints HTTP de integración protegidos (`/api/evaluacion/integracion/eventos/...`) para reaccionar ante liberaciones de cupo y ofertas emitidas (`RD-106`, `RD-107`).
- Garantizar concurrencia estricta (`FOR UPDATE` sobre el ciclo + `xmin` en `ListaDeEspera`) e idempotencia (`eventos_procesados`) para que dos liberaciones simultáneas o reenviadas jamás propongan dos veces la misma postulación.

**Non-Goals:**

- Implementar el cierre automático por vencimiento de vigencia ni el job Hangfire nocturno (pertenecen a HU-25; solo se preparan los índices y el método/marca necesarios en la tabla sin adelantarse a HU-25).
- Emitir cartas u ofertas de beca desde Evaluación (corresponde a Área 3, `D-06`).
- Implementar consumidores en `Ascenso.Comunicaciones` (solo se publican los eventos en `outbox` y se documenta el catálogo en `docs/ddd/area-6/15-eventos-de-dominio.md`).
- Implementar pantallas Next.js.

## Decisions

### 1. Modelo de dominio: `ListaDeEspera` y `EntradaDeListaDeEspera` (`RD-102` a `RD-105`)

Nuevo namespace `Ascenso.Evaluacion.Domain.ListasDeEspera`:

- Enum `EstadoDeEntradaEnListaDeEspera`: `EnEspera = 1`, `Propuesta = 2`, `Llamada = 3`.
- Enum `MotivoDeLiberacionDeCupo`: `OfertaRechazada = 1`, `OfertaExpirada = 2`, `BecaRevocada = 3`.
- Enum `ResultadoDePropuesta`: `PropuestaEmitida = 1`, `ListaVacia = 2`, `PresupuestoInsuficiente = 3`, `ListaVencidaOCerrada = 4`.
- Entidad interna `EntradaDeListaDeEspera`: `PostulacionId`, `PostulanteId`, `NombreDelPostulante`, `int Posicion` (`1, 2, 3…`), `Puntaje PuntajeConsolidado`, `Dinero MontoEstimado`, `EstadoDeEntradaEnListaDeEspera Estado`, `DateTimeOffset? PropuestaEn`, `Dinero? MontoLiberadoPropuesta`, `DateTimeOffset? LlamadaEn`.
- Raíz `ListaDeEspera : RaizDeAgregado`: identidad 1:1 `CicloId`, `ProgramaId`, `VigenciaDeListaDeEspera Vigencia`, `bool EstaCerrada`, `DateTimeOffset ConformadaEn`, `DateTimeOffset? CerradaEn`, `_entradas`.
- Operaciones de la raíz:
  1. **`Conformar(Ranking rankingEmitido, DateTimeOffset ahora)` (`RD-102`):** exige `rankingEmitido.Estado == EstadoRanking.Emitido` y `rankingEmitido.VigenciaListaDeEspera != null` (si no, `ListaDeEsperaErrors.RankingNoEmitido`). Toma `rankingEmitido.ParaListaDeEspera.OrderBy(p => p.Posicion)`, construye entradas `1..K` en estado `EnEspera` y registra `ListaDeEsperaConformada(CicloId, ProgramaId, Vigencia.Hasta, entradasResumen, ahora)` — donde cada elemento del resumen lleva `(PostulacionId, PostulanteId, NombreDelPostulante, Posicion, PuntajeConsolidado, MontoEstimado)` para que Comunicaciones pueda enviar `CA-24.6` sin volver a consultar Evaluación ni Postulaciones.
  2. **`ProponerSiguiente(Dinero montoLiberado, MotivoDeLiberacionDeCupo motivo, DateTimeOffset ahora)` (`RD-103`, `RD-105`):**
     - Verifica `EstaCerrada` o `Vigencia.Vencio(DateOnly.FromDateTime(ahora.UtcDateTime))` (`Hasta <= hoy` / vencida — nota: en `VigenciaDeListaDeEspera`, `Crear` exige `hasta > hoy`; evaluamos `Vencio(hoy)` como `hoy > Hasta`, es decir la lista sigue vigente hasta el fin del día `Hasta`, pasando a vencida cuando `hoy > Hasta`). Si está cerrada o vencida → devuelve `ResultadoDePropuesta.ListaVencidaOCerrada` (`FA-3`) sin cambiar estado ni emitir eventos.
     - Busca entradas en `Estado == EstadoDeEntradaEnListaDeEspera.EnEspera` ordenadas por `Posicion`.
     - Si no hay ninguna `EnEspera` (`FA-1`) → registra `CupoReintegradoPorListaVacia(CicloId, ProgramaId, montoLiberado.Valor, motivo, ahora)` y devuelve `(ListaVacia, null)`.
     - Busca la primera entrada `EnEspera` cuyo `MontoEstimado.CabeEn(montoLiberado)` (`CA-24.3`, `CA-24.4`).
     - Si ninguna cabe (`FA-2`) → toma la primera entrada `EnEspera` de la lista y registra `PresupuestoLiberadoInsuficienteParaListaDeEspera(CicloId, ProgramaId, montoLiberado.Valor, primera.PostulacionId, primera.MontoEstimado.Valor, motivo, ahora)` y devuelve `(PresupuestoInsuficiente, null)`.
     - Si encuentra la elegible → la marca `Propuesta` (`PropuestaEn = ahora`, `MontoLiberadoPropuesta = montoLiberado`), registra `PostulanteDeListaDeEsperaPropuesto(CicloId, ProgramaId, elegida.PostulacionId, elegida.PostulanteId, elegida.NombreDelPostulante, elegida.Posicion, elegida.PuntajeConsolidado.Valor, elegida.MontoEstimado.Valor, montoLiberado.Valor, motivo, ahora)` y devuelve `(PropuestaEmitida, elegida)`.
     - Importante (`CA-24.5`, `FA-5`): entradas que ya están `Propuesta` o `Llamada` **no** vuelven a proponerse ni se saltan automáticamente sin decisión previa en Área 3.
  3. **`RegistrarOfertaEmitida(PostulacionId postulacionId, DateTimeOffset ahora)` (`RD-104`):** busca la entrada por `postulacionId`; si existe y su estado es `Propuesta` o `EnEspera`, la pasa a `Llamada` (`LlamadaEn = ahora`) conservando intactos los números de `Posicion` y orden relativo de todas las demás (`paso 7`); si no existe o ya era `Llamada`, termina en no-op sin error.

**Alternativas descartadas:** eliminar físicamente la fila al emitir la oferta (se perdería la trazabilidad de `Llamadas` que además necesita HU-25 `CA-25.3`); renumerar todas las posiciones cuando alguien sale (viola `CA-24.6` donde al postulante se le notificó su número y el negocio dice "conservan su orden relativo").

### 2. Conformación atómica al emitir el ranking (`RD-102`)

`EmitirRankingHandler` recibe también `IListaDeEsperaRepository`:

1. Toma `FOR UPDATE` sobre el ciclo, ejecuta `ranking.Emitir(...)`.
2. Inmediatamente crea `ListaDeEspera.Conformar(ranking, ahora)` y llama `_listasDeEspera.Agregar(lista)`.
3. `TransaccionBehavior` confirma `Ranking`, `ListaDeEspera`, `bitacora` (`RankingEmitido`, `PostulacionRechazada` y `ListaDeEsperaConformada`) y `outbox` en una única transacción PostgreSQL.

**Alternativas descartadas:** conformarla vía `IManejadorDeEvento<RankingEmitido>` en `DespachadorDeOutbox` (consistencia eventual de hasta 1 minuto: provocaría que `GET /lista-de-espera` justo tras emitir devolviera 404 y requeriría recálculo redundante).

### 3. Consumo de eventos de Área 3/4 con idempotencia y `FOR UPDATE` (`RD-106`)

Se implementan dos comandos CQRS internos/de aplicación (que además exponen `IManejadorDeEvento` si en el futuro se conectan desde un bus):

- `ProponerSiguienteAlLiberarseCupo(Guid EventoId, Guid CicloId, decimal MontoLiberado, MotivoDeLiberacionDeCupo Motivo)` (`IRequest<Result<ResultadoDeLiberacionDto>>, IComando`)
- `RetirarDeListaDeEsperaAlEmitirOferta(Guid EventoId, Guid CicloId, Guid PostulacionId)` (`IRequest<Result<bool>>, IComando`)

Flujo dentro de la transacción de cada handler:
1. Consulta `IRegistroDeEventosProcesados.YaFueProcesado(eventoId, nombreDelManejador)` → si `true`, retorna éxito idempotente sin efecto ni eventos nuevos (`RD-106`).
2. Toma `ICicloDeEvaluacionRepository.ObtenerParaModificar(cicloId)` (`FOR UPDATE`) — serializa simultaneidad entre liberación, retiro y cierre (`RD-106`, `RD-107`).
3. Carga `ListaDeEspera` del ciclo (`ObtenerDelCiclo`; si no existe aún en el ciclo, retorna `ListaDeEsperaErrors.NoEncontrada` → 404 en HTTP sin marcar procesado).
4. Ejecuta `lista.ProponerSiguiente(...)` o `lista.RegistrarOfertaEmitida(...)`.
5. Registra `await _procesados.MarcarProcesado(eventoId, nombreDelManejador)` en la misma transacción de `TransaccionBehavior` / `UnidadDeTrabajo`.

### 4. Endpoints HTTP: Consulta del Coordinador e Integración protegida (`RD-107`)

1. **`ListaDeEsperaController`** bajo `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/lista-de-espera`:
   - Política: `[Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorDelPrograma)]` (JWT + rol `Coordinador` + `amr: otp` + `IRequiereProgramaACargo`).
   - `GET /` → `ObtenerListaDeEspera`: valida `ICatalogoDeCiclos.ObtenerDelPrograma` (`RD-46`), consulta `ILecturaDeListaDeEspera` (`AsNoTracking`), devuelve `ListaDeEsperaDto`: `CicloId`, `ProgramaId`, `VigenciaHasta`, `Estado` (`Vigente` | `Vencida` | `Cerrada`), `Entradas` (todas las `EnEspera` y `Propuesta` ordenadas por `Posicion` con `PostulacionId`, `PostulanteId`, `NombreDelPostulante`, `Posicion`, `PuntajeConsolidado`, `MontoEstimado`, `Estado`, `PropuestaEn`, `MontoLiberadoPropuesta`), y `Llamadas` (entradas en `Llamada` para trazabilidad). Responde `200`, `401`, `403`, `404`.
2. **`IntegracionEventosController`** bajo `/api/evaluacion/integracion/eventos`:
   - Política nueva **`IntegracionDeEventos`** en `ConfiguracionDeSeguridad.cs`: exige usuario autenticado por JWT Keycloak con rol **`Integracion`** (para llamadas servicio-a-servicio de Área 3/4 o bus) **o** rol **`Coordinador`** con `amr: otp` (para administración/pruebas E2E con Keycloak real). Nunca anónimo (`401`/`403`).
   - `POST /cupo-liberado` (`EventoId`, `CicloId`, `MontoLiberado`, `Motivo` → `OfertaRechazada` | `OfertaExpirada` | `BecaRevocada`) → `ProponerSiguienteAlLiberarseCupo` (`200` con `ResultadoDeLiberacionDto`, `400`, `401`, `403`, `404`, `409`).
   - `POST /oferta-emitida` (`EventoId`, `CicloId`, `PostulacionId`) → `RetirarDeListaDeEsperaAlEmitirOferta` (`200` con `{ procesado: true, retirada: bool }`, `400`, `401`, `403`, `404`, `409`).

### 5. Persistencia aditiva (`Hu24ListaDeEspera`)

Migración EF Core `Hu24ListaDeEspera`, esquema `evaluacion`:

- **`evaluacion.lista_de_espera`**: `ciclo_id` (PK uuid), `programa_id` (uuid), `vigencia_hasta` (date), `esta_cerrada` (boolean), `conformada_en` (timestamptz), `cerrada_en` (timestamptz null), `xmin` (`IsRowVersion()`). Índice `(esta_cerrada, vigencia_hasta)` pensando en HU-25.
- **`evaluacion.entrada_de_lista_de_espera`**: PK compuesta `(ciclo_id, postulacion_id)`, `postulante_id` (uuid), `nombre_del_postulante` (varchar 200), `posicion` (int), `puntaje_consolidado` (numeric 5,2), `monto_estimado` (numeric 12,2), `estado` (varchar 20), `propuesta_en` (timestamptz null), `monto_liberado_propuesta` (numeric 12,2 null), `llamada_en` (timestamptz null). Índice único `(ciclo_id, posicion)`.

### 6. Reglas implícitas fijadas (`RD-102` a `RD-107`)

- **RD-102 — Conformación atómica al emitir el ranking (`CA-24.1`, `CA-24.6`):** `EmitirRanking` conforma `ListaDeEspera` y emite `ListaDeEsperaConformada` (con el detalle por postulante y la vigencia) dentro de la misma transacción que `RankingEmitido`, sin modificar el estado `En evaluación` de ninguna postulación (`CA-24.2`).
- **RD-103 — Propuesta estrictamente en `EnEspera` y sin autoasignación (`CA-24.3`–`CA-24.5`, `FA-5`, `D-06`):** `ProponerSiguiente` solo evalúa entradas `EnEspera` por orden ascendente de `Posicion` eligiendo la primera cuyo `MontoEstimado <= montoLiberado`; una entrada `Propuesta` no se vuelve a proponer ni se salta si llegan más liberaciones y el sistema nunca emite ofertas automáticamente.
- **RD-104 — Retiro conservando orden relativo (`paso 7`):** `RegistrarOfertaEmitida` pasa la entrada de `Propuesta` (o `EnEspera`) a `Llamada` sin renumerar las restantes ni reordenar la lista, manteniendo trazabilidad de quién salió por oferta emitida y siendo idempotente si la postulación no estaba en la lista.
- **RD-105 — Alternativas trazables ante lista vacía, monto insuficiente o lista vencida (`FA-1` a `FA-3`):** si `EstaCerrada` o `hoy > Vigencia.Hasta`, no propone ni emite eventos (`FA-3`); si no hay `EnEspera`, registra `CupoReintegradoPorListaVacia` (`FA-1`); si ninguna `EnEspera` cabe en `montoLiberado`, registra `PresupuestoLiberadoInsuficienteParaListaDeEspera` con el monto liberado y el de la primera de la lista (`FA-2`).
- **RD-106 — Idempotencia y serialización por ciclo:** todo evento externo (`ProponerSiguienteAlLiberarseCupo` y `RetirarDeListaDeEsperaAlEmitirOferta`) valida primero `eventos_procesados` por `(EventoId, Manejador)` y toma `FOR UPDATE` sobre `CicloDeEvaluacion` antes de cargar y mutar `ListaDeEspera` (con `xmin` como respaldo).
- **RD-107 — Consulta acotada y endpoints de integración protegidos (`FA-4`):** `GET /lista-de-espera` exige JWT de `Coordinador` + `amr: otp` + programa a cargo (`RD-46`); los endpoints HTTP de integración (`/api/evaluacion/integracion/eventos/...`) exigen política `IntegracionDeEventos` (rol `Integracion`, o `Coordinador` con `amr: otp`) sin permitir llamadas anónimas.

## Risks / Trade-offs

- **[Transporte HTTP vs. bus aún sin definir para eventos de Área 3/4]** → El núcleo reside en comandos/manejadores MediatR puros (`ProponerSiguienteAlLiberarseCupo`, `RetirarDeListaDeEsperaAlEmitirOferta`), de modo que `IntegracionEventosController` es un adaptador delgado reemplazable sin tocar Application ni Domain cuando el equipo elija el bus.
- **[Vigencia de `DateOnly` frente a zona horaria UTC]** → Se usa la misma convención `DateOnly.FromDateTime(ahora.UtcDateTime)` que `EmitirRankingHandler` (`EmitirRanking.cs:55`), donde `VigenciaListaDeEspera` vence cuando `hoy > Vigencia.Hasta` (vigente inclusive el día `Hasta`).
- **[No renumerar `Posicion` al pasar una entrada a `Llamada`]** → Mantiene coherencia con la posición notificada al postulante en `CA-24.6`; las consultas ordenan por `Posicion` ascendente filtrando por estado activo (`EnEspera` / `Propuesta`).
- **[Comunicación saliente sin `Ascenso.Comunicaciones`]** → Los 4 eventos quedan persistidos en `bitacora` y `outbox` y verificados en Testcontainers + Docker real; una falla del despachador HTTP hacia Área 6 no revierte la transacción (`D-A2-09`).

## Migration Plan

1. **Base de datos:** generar y aplicar la migración aditiva `Hu24ListaDeEspera` (tablas `evaluacion.lista_de_espera` y `evaluacion.entrada_de_lista_de_espera`). No afecta filas existentes de rankings, evaluaciones ni bitácora.
2. **Backfill opcional:** los rankings ya emitidos antes de desplegar HU-24 pueden ignorarse en pruebas/nuevos ciclos porque los despliegues anteriores no producían listas; la migración no falla con tablas vacías.
3. **Rollback:** revertir la aplicación primero; las dos tablas nuevas quedan sin uso sin romper HU-14 a HU-23.

## Open Questions

- Ninguna pendiente dentro de `Ascenso.Evaluacion`; los payloads finales hacia Área 6 quedan documentados en `docs/ddd/area-6/15-eventos-de-dominio.md`.
