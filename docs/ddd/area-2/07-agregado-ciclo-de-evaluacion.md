# 07 · Agregado CicloDeEvaluacion (core)

**HU:** HU-15, HU-16, HU-19 · **RF:** RF-06, RF-07, RF-08

```csharp
public class CicloDeEvaluacion : RaizDeAgregado
{
    public CicloId Id { get; }
    public ProgramaId ProgramaId { get; }
    public Rubrica Rubrica { get; private set; }
    public PeriodoDeRevision Periodo { get; private set; }          // NoIniciado | Abierto(fechaLimite) | Cerrado(fecha)
    private readonly List<ExcepcionDeEvaluadorUnico> _excepciones = new();

    // HU-15
    public void DefinirCriterios(IEnumerable<DefinicionDeCriterio> criterios,
                                 UmbralDeDiscrepancia umbral,
                                 PuntajeMinimoDeAprobacion? minimo);  // edita el Borrador o la Vigente; falla si Congelada
    public void GuardarRubrica(IReloj reloj);                        // valida y pasa a Vigente → RubricaGuardada / RubricaModificada

    // HU-16
    public void RegistrarAsignacion(FechaLimite fechaLimiteSiEsPrimera, IReloj reloj);
    //   si Periodo es NoIniciado: exige rúbrica Vigente, abre el periodo, congela la rúbrica → RubricaCongelada
    public void AutorizarEvaluadorUnico(PostulacionId postulacionId, Justificacion justificacion,
                                        UsuarioId coordinadorId, IReloj reloj); // → ExcepcionDeEvaluadorUnicoAutorizada
    public int MinimoDeEvaluacionesPara(PostulacionId postulacionId);           // 2, o 1 con excepción

    // HU-19
    public void CerrarPeriodoDeRevision(AvanceDeRevision avance, UsuarioId coordinadorId, IReloj reloj);
    //   falla si hay evaluaciones válidas pendientes o postulaciones bajo el mínimo → PeriodoDeRevisionCerrado

    public bool RevisionAbierta => Periodo.EstaAbierto;
}
```

**`Rubrica`** (entidad interna, no se accede desde fuera del ciclo):

```csharp
public class Rubrica
{
    private readonly List<Criterio> _criterios = new();
    public EstadoRubrica Estado { get; private set; }               // Borrador | Vigente | Congelada
    public UmbralDeDiscrepancia Umbral { get; private set; }
    public PuntajeMinimoDeAprobacion? PuntajeMinimo { get; private set; }

    internal void Validar()
    {
        var suma = _criterios.Sum(c => c.Peso.Valor);
        if (suma != 100m) throw new PesosNoSumanCienException(suma);  // "La suma de los pesos debe ser exactamente 100%. Suma actual: {X}%"
        // cada Peso > 0 y cada RangoDePuntuacion válido ya lo garantizan sus Value Objects
    }

    internal void Congelar() => Estado = EstadoRubrica.Congelada;

    // Fórmula de las convenciones del Área 2:  P = Σ (nota_i − min_i) / (max_i − min_i) · w_i
    public Puntaje CalcularPuntaje(IReadOnlyCollection<NotaDeCriterio> notas) { ... }
}
```

- **Fábrica:** `CicloDeEvaluacion.Abrir(cicloId, programaId)` crea el ciclo con rúbrica en Borrador; `RubricaFactory.CopiarDe(rubricaAnterior)` copia criterios del ciclo anterior (HU-15 paso 2) como nuevo Borrador.
- La rúbrica se fija **por ciclo** para no alterar evaluaciones de ciclos pasados (nota de HU-15).
