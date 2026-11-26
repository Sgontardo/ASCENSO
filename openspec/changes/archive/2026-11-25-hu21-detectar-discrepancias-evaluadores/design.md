# Design: HU-21 Detectar discrepancias entre evaluadores

## Context

Ver `proposal.md` (Why) y `specs/evaluacion/spec.md` (contrato observable). La base de HU-20 ya existe en `src/Evaluacion`:

- `Discrepancia.Entre` devuelve `null` con menos de dos puntajes y calcula `máx − mín` con dos decimales (`src/Evaluacion/Ascenso.Evaluacion.Domain/Rankings/ValoresDelRanking.cs`). `UmbralDeDiscrepancia.EsSuperadoPor` ya aplica comparación estricta `>` (`src/Evaluacion/Ascenso.Evaluacion.Domain/Ciclos/ValoresDeLaRubrica.cs`).
- `ConsolidarEvaluacionesHandler` selecciona únicamente evaluaciones Enviadas con puntaje (`src/Evaluacion/Ascenso.Evaluacion.Application/Rankings/Consolidar/ConsolidarEvaluaciones.cs`). `ServicioDeConsolidacion` calcula la diferencia y crea la marca cuando supera el umbral (`src/Evaluacion/Ascenso.Evaluacion.Domain/Rankings/ServicioDeConsolidacion.cs`).
- En recálculo, `Ranking.AplicarConsolidacion` conserva actualmente **todas** las discrepancias con `Resuelta = true` (`src/Evaluacion/Ascenso.Evaluacion.Domain/Rankings/Ranking.cs`), sin distinguir `DecisionJustificada` de `EvaluacionAdicional`; esto contradice HU-21 FA-3.
- El agregado ya registra un `RankingConsolidado` y un `DiscrepanciaDetectada` por discrepancia pendiente (`src/Evaluacion/Ascenso.Evaluacion.Domain/Rankings/Ranking.cs`). El primero solo contiene cantidades y el segundo contiene postulación, puntajes, diferencia y umbral (`src/Evaluacion/Ascenso.Evaluacion.Domain/Rankings/EventosDelRanking.cs`).
- `PosicionEnRanking.TieneDiscrepanciaSinResolver` y `Ranking.PuedeEmitirse` ya impiden emitir con discrepancias pendientes (`src/Evaluacion/Ascenso.Evaluacion.Domain/Rankings/Ranking.cs`). La discrepancia ya se persiste como objeto de valor de la posición (`src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Persistencia/EvaluacionDbContext.cs`).
- La unidad de trabajo escribe bitácora y outbox en la transacción del cambio (`src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Persistencia/UnidadDeTrabajo.cs`). El despachador publica después, con entrega al menos una vez (`src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Mensajeria/DespachadorDeOutbox.cs`).
- La consulta y el comando devuelven `RankingDto`; su posición ya expone diferencia y si está resuelta, pero no la marca explícita (`src/Evaluacion/Ascenso.Evaluacion.Application/Rankings/RankingDtos.cs`). Las rutas existentes están protegidas por la política de Coordinador del programa (`src/Evaluacion/Ascenso.Evaluacion.Api/Controllers/RankingController.cs`).
- `src/` solo contiene `Becas.*` y `Evaluacion`. `Ascenso.Comunicaciones` (Área 6 / HU-62) aún no existe en `src/`, por lo que HU-21 cierra íntegramente su alcance dentro de `Ascenso.Evaluacion` y deja documentado el contrato en `docs/ddd/area-6/15-eventos-de-dominio.md`.

Restricciones: DDD + Hexagonal, dominio sin infraestructura, CQRS, TDD, lenguaje ubicuo y estados oficiales. No se creará un estado de Postulación ni una máquina de estados paralela para la marca. HU-22 conserva la propiedad de los métodos de resolución.

## Goals / Non-Goals

**Goals:**

- Cerrar con pruebas los criterios de umbral, una evaluación, tres o más evaluaciones, exclusión de Anuladas y persistencia de la marca.
- Alinear el recálculo con FA-3 (`RD-87`) y mantener intacto el bloqueo de emisión de HU-20.
- Publicar un resumen completo y consistente (`RD-88`) por ejecución de consolidación sin romper mensajes anteriores (`RD-89`).
- Exponer `EnDiscrepancia` en el DTO existente sin duplicar ese dato en PostgreSQL (`RD-90`).
- Garantizar la publicación atómica por outbox del contrato `RankingConsolidado.Discrepancias` y su tolerancia a fallos temporales del despachador (`D-A2-09`).

**Non-Goals:**

- Implementar `PedirEvaluacionAdicional`, `ConfirmarPuntajeEnDiscrepancia` o `ResolverDiscrepanciaPorDecision`: pertenecen a HU-22.
- Implementar el consumidor, traductor, plantillas o SignalR dentro de `Ascenso.Comunicaciones` (Área 6 / HU-62).
- Añadir pantallas Next.js, endpoints de Evaluación, tablas, columnas o migraciones.
- Enviar alertas retroactivas por consolidaciones anteriores ni agrupar alertas de ejecuciones distintas.
- Introducir SignalR, correo o llamadas sincrónicas a Comunicaciones dentro de `Ascenso.Evaluacion`.

## Decisions

### 1. Reutilizar el agregado `Ranking` y derivar la marca, sin persistir un estado adicional

Se conservan `Discrepancia.Entre`, `UmbralDeDiscrepancia.EsSuperadoPor` y `ServicioDeConsolidacion` como única ruta de cálculo. La presencia de `Discrepancia` en `PosicionEnRanking` sigue representando una discrepancia sobre el umbral; `TieneDiscrepanciaSinResolver` determina si la marca está pendiente.

`PosicionEnRankingDto` agrega el booleano `EnDiscrepancia`, proyectado desde `TieneDiscrepanciaSinResolver`. Por tanto:

- diferencia menor o igual al umbral o una sola evaluación → `Discrepancia = null` y `EnDiscrepancia = false`;
- diferencia sobre el umbral sin resolver → diferencia persistida y `EnDiscrepancia = true`;
- discrepancia histórica resuelta por decisión → se conserva su información, pero `EnDiscrepancia = false`.

No se agrega una columna booleana ni un campo de estado en Postulaciones. La máquina `Preliminar → Emitido` y la especificación `PuedeEmitirse` permanecen como están.

**Alternativas descartadas:** persistir un estado `EnDiscrepancia` en Postulación (viola CA-21.5 y RN-26); añadir una columna derivada (puede quedar desincronizada con `Discrepancia.Resuelta`); crear otro agregado para una regla que ya pertenece a Ranking.

### 2. Conservar en recálculo únicamente resoluciones por `DecisionJustificada` (`RD-87`)

`Discrepancia` centralizará la constante de dominio `FormaDecisionJustificada = "DecisionJustificada"` (nombre ya definido en `docs/ddd/area-2/13-eventos-de-dominio.md`) y la propiedad derivada `EsDecisionJustificada` (`Resuelta && string.Equals(FormaDeResolucion, FormaDecisionJustificada, StringComparison.Ordinal)`), evitando repetir literales mágicos entre clases. `ServicioDeConsolidacion`, que ya recibe las resoluciones previas desde `Ranking.AplicarConsolidacion`, conservará una previa únicamente cuando `previa.EsDecisionJustificada` sea verdadero:

- Una previa `DecisionJustificada` conserva resolución, forma y justificación; no genera otro `DiscrepanciaDetectada` ni entra en el resumen de pendientes.
- Una previa `EvaluacionAdicional`, una forma desconocida o una marca sin resolver se evalúa otra vez con todos los puntajes Enviados vigentes. Si el resultado sigue sobre el umbral, queda pendiente y vuelve al evento detallado y al resumen de esa ejecución.
- No se cambia el formato persistido `discrepancia_forma` ni se agregan enums, métodos de restauración o estados de HU-22 en esta historia. La regla se prueba tanto en `ServicioDeConsolidacion` como a través de `Ranking.Recalcular`, sin reflexión ni utilidades de producción exclusivas para pruebas.

**Alternativas descartadas:** conservar toda resolución (comportamiento actual, rompe FA-3); reevaluar también decisiones justificadas (anula la decisión del Coordinador); implementar la resolución dentro de esta HU (invade HU-22).

### 3. Añadir el resumen a `RankingConsolidado` como contrato aditivo (`RD-88`, `RD-89`)

`RankingConsolidado` incorpora una colección `Discrepancias` con getter respaldado por campo y setter `init` null-safe (no como nuevo parámetro posicional obligatorio del constructor), para conservar la deserialización de mensajes antiguos sin el campo o con `"discrepancias": null`:

```csharp
private readonly IReadOnlyList<ResumenDeDiscrepancia> _discrepancias = Array.Empty<ResumenDeDiscrepancia>();

public IReadOnlyList<ResumenDeDiscrepancia> Discrepancias
{
    get => _discrepancias;
    init => _discrepancias = value ?? Array.Empty<ResumenDeDiscrepancia>();
}
```

Cada elemento es un `ResumenDeDiscrepancia` de dominio con:

| Campo | Contenido |
|---|---|
| `PostulacionId` | Identificador de la postulación marcada |
| `NombreDelPostulante` | Nombre ya disponible en la posición para componer la alerta |
| `Diferencia` | Discrepancia calculada con dos decimales |
| `Umbral` | Umbral de la rúbrica aplicado en esa ejecución |

La colección se construye desde el mismo conjunto de resultados pendientes usado para `CantidadDeDiscrepancias` y para los eventos `DiscrepanciaDetectada`; no se vuelve a consultar ni se recalcula. El contrato de `DiscrepanciaDetectada` no cambia y sigue llevando los puntajes exigidos por la bitácora. El resumen no incluye notas, comentarios ni puntajes individuales.

Una ejecución sin pendientes publica `Discrepancias = []`. Un mensaje anterior sin la propiedad o con `null` se deserializa con lista vacía no nula y no produce alerta retroactiva. En las pruebas automatizadas, la colección se comparará por equivalencia/contenido (`BeEquivalentTo`) en lugar de depender de igualdad de `record` por referencia sobre `IReadOnlyList`.

**Alternativas descartadas:**

- Una notificación por cada `DiscrepanciaDetectada`: produciría N alertas y falla CA-21.4.
- Agrupar eventos individuales en Comunicaciones por correlación: el transporte actual no ofrece un límite de lote confiable ni garantiza el orden de llegada.
- Convertir `DiscrepanciaDetectada` en evento de lista: rompe su contrato y la trazabilidad por postulación.
- Crear otro evento de dominio agregado: añadiría una segunda entrada de bitácora para el mismo hecho sin aportar una decisión nueva. El evento `RankingConsolidado` ya representa el final de la ejecución.

### 4. Contrato publicado en outbox hacia Comunicaciones (Área 6 / HU-62, `D-A2-09`)

Alineado con `D-A2-09` y con el alcance adoptado en HU-16 a HU-20, `Ascenso.Evaluacion` no invoca canales de notificación ni implementa lógica del Área 6: su responsabilidad termina al persistir atómicamente el outbox y despacharlo en segundo plano vía Hangfire (`DespachadorDeOutbox`). Una falla temporal al despachar el outbox no revierte la consolidación ni la bitácora y conserva el mensaje pendiente para reintento.

Se documenta en `docs/ddd/area-2/13-eventos-de-dominio.md` y en `docs/ddd/area-6/15-eventos-de-dominio.md` que el disparador de notificación para Comunicaciones es `RankingConsolidado` (condicionado a `Discrepancias` no vacía → una única alerta «Discrepancias detectadas» para el Coordinador responsable del `ProgramaId`), mientras que `DiscrepanciaDetectada` permanece para Auditoría y bitácora detallada por postulación.

**Alternativas descartadas:** enviar correo o SignalR desde Evaluación (viola la separación del servicio de notificaciones y acopla la transacción al canal); implementar código de `Ascenso.Comunicaciones` dentro de HU-21 (bloquearía la historia por dependencias de otra área cuando `Ascenso.Comunicaciones` aún no existe en `src/`).

### 5. CQRS, autorización y persistencia sin cambios estructurales (`RD-90`)

- El comando `ConsolidarEvaluaciones` mantiene sus puertos, orden de llamadas externas y bloqueo `FOR UPDATE`; no se añaden responsabilidades de notificación al handler.
- La consulta `ObtenerRanking` y la lectura sin tracking reutilizan `RankingDto.Desde`, por lo que la nueva marca `EnDiscrepancia` se proyecta igual en comando y consulta (`src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Persistencia/LecturaDeEvaluaciones.cs`).
- No hay cambios en EF Core: el resumen vive en JSON de bitácora/outbox y `EnDiscrepancia` es derivado.
- Se aplican Aggregate, Value Object, Domain Service, Specification, Domain Event y Transactional Outbox; no se introduce un patrón nuevo.

Autorización en los endpoints afectados:

| Endpoint | Cambio funcional | Autorización |
|---|---|---|
| `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking` | Nueva propiedad `EnDiscrepancia` por posición | JWT Keycloak, rol Coordinador, `amr: otp` y programa a cargo; otro programa sigue devolviendo 404 |
| `POST .../ranking/consolidacion` | Detección completa y resumen en eventos | Misma política y alcance; comportamiento 401/403/404/409/422 existente |
| `POST .../ranking/emision` | Sin cambio de contrato; se verifica el bloqueo existente | Misma política y alcance |

### 6. Reglas implícitas fijadas para implementación (`RD-87` a `RD-90`)

- **RD-87 — Recálculo selectivo de discrepancias (HU-21 FA-3):** al recalcular un ranking `Preliminar`, solo las discrepancias resueltas por `DecisionJustificada` (`Discrepancia.EsDecisionJustificada`) se conservan sin reevaluación; las resueltas por `EvaluacionAdicional` y cualquier otra marca vuelven a evaluarse con los puntajes vigentes.
- **RD-88 — Resumen agregado único y coherente (HU-21 CA-21.4):** `RankingConsolidado.Discrepancias` expone exactamente el mismo conjunto de discrepancias pendientes que origina `CantidadDeDiscrepancias` y los eventos `DiscrepanciaDetectada` (postulación, nombre, diferencia y umbral, sin notas ni puntajes individuales); si está vacía, no debe disparar alerta.
- **RD-89 — Compatibilidad hacia atrás sin reprocesamiento:** la ausencia del campo `discrepancias` o el valor `null` en mensajes `RankingConsolidado` previos deserializa automáticamente a una lista vacía no nula.
- **RD-90 — Marca derivada sin columna ni estado en Postulaciones (HU-21 CA-21.5):** `PosicionEnRankingDto.EnDiscrepancia` se deriva exclusivamente de `TieneDiscrepanciaSinResolver`, sin columna adicional en PostgreSQL ni transición de estado de la postulación (permanece `En evaluación`).

Estas reglas quedan documentadas en `docs/ddd/area-2/` (`09`, `11`, `12`, `13`, `16` y `18`) y en `docs/ddd/area-6/15-eventos-de-dominio.md`.

## Risks / Trade-offs

- **[HU-62 aún no está implementada en Área 6]** → `Ascenso.Evaluacion` no queda bloqueado: se prueba de extremo a extremo la generación atómica en PostgreSQL (`bitacora` y `outbox`) y la tolerancia a fallos de despacho; Comunicaciones consumirá el contrato `RankingConsolidado.Discrepancias` documentado en `docs/ddd/area-6/15-eventos-de-dominio.md` cuando se implemente HU-62.
- **[Mensajes antiguos sin `Discrepancias` o con `null`]** → Setter `init` null-safe con valor por omisión vacío y pruebas explícitas de deserialización.
- **[Desalineación entre cantidad, resumen y eventos individuales]** → Una única colección fuente dentro de `AplicarConsolidacion` y pruebas que comparan los tres contratos.
- **[Comparación textual de la forma de resolución]** → Centralizada en `Discrepancia.FormaDecisionJustificada` y `Discrepancia.EsDecisionJustificada`; HU-22 podrá extenderla sin romper esta regla.
- **[Datos personales en eventos]** → El resumen contiene identificador, nombre, diferencia y umbral, pero no notas ni comentarios.

## Migration Plan

1. **Evaluación autónoma (este change):** aplicar TDD por capas (`Domain → Application → Infrastructure/API`), verificar con PostgreSQL (Testcontainers), Keycloak real (Docker) y suite completa. No requiere migración PostgreSQL ni cambios en tablas existentes.
2. **Rollback:** si se revierte Evaluación, los consumidores anteriores ignoran la propiedad JSON adicional y no hay esquema de base de datos que revertir.

## Open Questions

- Ninguna pendiente dentro de `Ascenso.Evaluacion` (el enlace web en la plantilla de Comunicaciones se definirá en el Área 6 / HU-62 sin afectar el contrato de `RankingConsolidado`).
