# 09 · Agregado Ranking (core)

**HU:** HU-20, HU-21, HU-22, HU-23 · **RF:** RF-09, RF-10

```csharp
public class Ranking : RaizDeAgregado
{
    public CicloId CicloId { get; }
    public EstadoRanking Estado { get; private set; }              // Preliminar | Emitido
    public LineaDeCorte LineaDeCorte { get; private set; }
    public CondicionesDeOtorgamiento Condiciones { get; private set; } // cupo y presupuesto usados
    private readonly List<PosicionEnRanking> _posiciones = new();
    private readonly List<CasoLimite> _casosLimite = new();

    // HU-22 (RD-92, RD-93, RD-95): verifica EvaluacionAdicionalVigente (FechaLimiteAdicional > ahora) vía AsegurarResolucionPendiente
    public Result ResolverDiscrepanciaPorDecision(PostulacionId id, Justificacion justificacion,
                                                IReadOnlyList<Evaluacion> evaluacionesDeLaPostulacion,
                                                Decisor decisor, ConflictosDelDecisor conflictos,
                                                DateTimeOffset ahora); // → DiscrepanciaResuelta (ActorId = coordinador)
    public Result RecalcularYResolverPorEvaluacionAdicional(CicloDeEvaluacion ciclo, PostulacionId id,
                                                            EvaluacionId evaluacionAdicionalId, UsuarioId evaluadorId,
                                                            IReadOnlyList<PostulacionAConsolidar> postulaciones,
                                                            CondicionesDeOtorgamiento condiciones,
                                                            ServicioDeConsolidacion servicio, PoliticaDeLineaDeCorte politica,
                                                            DateTimeOffset ahora); // → DiscrepanciaResuelta + eventos del estado final
    public void Recalcular(IReadOnlyList<ResultadoDeConsolidacion> resultados, PoliticaDeLineaDeCorte politica);
    //   solo Preliminar (CA-20.7); conserva sin reevaluar únicamente las resueltas por DecisionJustificada (HU-21 FA-3, RD-87)

    // HU-23 (RD-96 a RD-101)
    public Result ResolverCasoLimite(CasoLimiteId casoId, IReadOnlyList<SeleccionJustificada> seleccionadas,
                                     IReadOnlyList<PostulacionId> ordenParaListaDeEspera,
                                     string? justificacionGeneral, Decisor decisor,
                                     ConflictosDelDecisor conflictos, DateTimeOffset ahora); // → CasoLimiteResuelto (sin notificaciones)

    // HU-20
    public void Emitir(VigenciaDeListaDeEspera vigencia, Decisor decisor, IReloj reloj);
    //   falla si hay discrepancias o casos límite sin resolver → RankingEmitido

    public IReadOnlyList<PosicionEnRanking> Seleccionadas { get; }
    public IReadOnlyList<PosicionEnRanking> ParaListaDeEspera { get; }
    public IReadOnlyList<PosicionEnRanking> BajoPuntajeMinimo { get; }
}
```

**`PosicionEnRanking`** (entidad interna): `Posicion`, `PostulacionId`, `PostulanteId`, `PuntajeConsolidado`, `MontoEstimado` (`Dinero`), `Discrepancia?` (VO con `Resuelta`, `FormaDeResolucion`), `UbicacionRespectoDelCorte` (`DentroDelCorte | ListaDeEspera | BajoPuntajeMinimo`). Expone `TieneDiscrepanciaSinResolver` → `EnDiscrepancia` en lectura sin crear estado en Postulación (CA-21.5, RD-90).

**`CasoLimite`** (entidad interna): `Tipo` (`Empate | PresupuestoInsuficiente`), postulaciones involucradas, `CuposEnDisputa` (N), `PresupuestoRestante`, `Resuelto`, `Resolucion?` (`ResolucionDeCasoLimite`).

Reglas de `ResolverCasoLimite` (HU-23, `RD-96` a `RD-100`):

- Solo ranking `Preliminar`, caso pendiente (`!Resuelto`), y decisor `Coordinador` responsable o `JefaturaDelComite` activa (RD-99).
- El decisor no tiene conflicto con **ninguna** de las postulaciones involucradas ni seleccionadas → si no, `Error.AccesoDenegado` (FA-4, RD-100).
- En empate, la cantidad de seleccionadas es **exactamente N** (CA-23.2, FA-2) y `N` cabe siempre en cupo y presupuesto restantes (`PoliticaDeLineaDeCorte`, RD-96).
- Cada seleccionada lleva `Justificacion` no vacía (si falta → `"Es obligatorio justificar la decisión final"`, CA-23.3, FA-3).
- La suma de montos cabe en el presupuesto restante (FA-5).
- En presupuesto insuficiente se permite dejar el cupo sin asignar (con justificación general no vacía, FA-1) o elegir una o más posteriores que sí caben; las seleccionadas pasan a `DentroDelCorte`, las que no cupieron (o empatadas no elegidas) encabezan `ListaDeEspera`, se renumeran posiciones y se recalcula `LineaDeCorte` (CA-23.4, RD-97, RD-98).

## Estados del ranking

```mermaid
stateDiagram-v2
    [*] --> Preliminar : Ranking.Consolidar con revisión Cerrada
    Preliminar --> Preliminar : Recalcular
    Preliminar --> Preliminar : ResolverDiscrepanciaPorDecision o por evaluación adicional
    Preliminar --> Preliminar : ResolverCasoLimite
    Preliminar --> Emitido : Emitir sin discrepancias ni empates bloqueantes
    Emitido --> [*]
    note right of Emitido
      Emitido es definitivo e inmodificable.
      RankingEmitido crea ListaDeEspera.Conformar y PostulacionRechazada
      para las posiciones BajoPuntajeMinimo.
    end note
```

## Cálculo, desempate y línea de corte

```mermaid
flowchart LR
    A["Evaluaciones Enviadas por postulación"] --> B["ServicioDeConsolidacion: promedio simple sin Anuladas"]
    B --> C{"¿Diferencia mayor al umbral de la rúbrica?"}
    C -->|"Sí"| D["Posición con Discrepancia sin resolver"]
    C -->|"No"| E["Orden: puntaje descendente, RecibidaEn ascendente y PostulacionId"]
    D --> E
    E --> F{"¿Puntaje mínimo de aprobación configurado?"}
    F -->|"No lo alcanza"| G["Ubicación BajoPuntajeMinimo"]
    F -->|"Lo alcanza o no configurado"| H["PoliticaDeLineaDeCorte agrupa por puntaje"]
    H --> I{"¿El grupo cabe en cupo y presupuesto?"}
    I -->|"Sí"| J["Ubicación DentroDelCorte"]
    I -->|"No y hay empate"| K["CasoLimite Empate"]
    I -->|"No cabe en presupuesto"| L["CasoLimite PresupuestoInsuficiente"]
    H -->|"Sin cupo o presupuesto"| M["Corte en cero con alerta y todos a ListaDeEspera"]
    J --> N["Ranking Preliminar"]
    K --> N
    L --> N
    M --> N
    G --> N
    N --> O{"¿PuedeEmitirse?"}
    O -->|"Sin discrepancias y sin Empate pendiente"| P["Ranking Emitido"]
    O -->|"No"| Q["Resolver discrepancias o casos límite antes de emitir"]
```
