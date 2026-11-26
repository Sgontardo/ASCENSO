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

    // HU-23
    public void ResolverCasoLimite(CasoLimiteId casoId, IReadOnlyList<SeleccionJustificada> seleccionadas,
                                   IReadOnlyList<PostulacionId> ordenParaListaDeEspera,
                                   Decisor decisor, ConflictosDelDecisor conflictos, IReloj reloj); // → CasoLimiteResuelto

    // HU-20
    public void Emitir(VigenciaDeListaDeEspera vigencia, Decisor decisor, IReloj reloj);
    //   falla si hay discrepancias o casos límite sin resolver → RankingEmitido

    public IReadOnlyList<PosicionEnRanking> Seleccionadas { get; }
    public IReadOnlyList<PosicionEnRanking> ParaListaDeEspera { get; }
    public IReadOnlyList<PosicionEnRanking> BajoPuntajeMinimo { get; }
}
```

**`PosicionEnRanking`** (entidad interna): `Posicion`, `PostulacionId`, `PostulanteId`, `PuntajeConsolidado`, `MontoEstimado` (`Dinero`), `Discrepancia?` (VO con `Resuelta`, `FormaDeResolucion`), `UbicacionRespectoDelCorte` (`DentroDelCorte | ListaDeEspera | BajoPuntajeMinimo`). Expone `TieneDiscrepanciaSinResolver` → `EnDiscrepancia` en lectura sin crear estado en Postulación (CA-21.5, RD-90).

**`CasoLimite`** (entidad interna): `Tipo` (`Empate | PresupuestoInsuficiente`), postulaciones involucradas, `CuposEnDisputa` (N), `PresupuestoRestante`, `Resolucion?`.

Reglas de `ResolverCasoLimite` (HU-23):

- El decisor no tiene conflicto con **ninguna** de las postulaciones involucradas → si no, `DecisorConConflictoException` (FA-4).
- En empate, la cantidad de seleccionadas es **exactamente N** (CA-23.2).
- Cada seleccionada lleva `Justificacion` (CA-23.3).
- La suma de montos cabe en el presupuesto restante (FA-5).
- En presupuesto insuficiente se permite dejar el cupo sin asignar o elegir una posterior que sí cabe; la que no cabe queda primera en la lista de espera (CA-23.4).
