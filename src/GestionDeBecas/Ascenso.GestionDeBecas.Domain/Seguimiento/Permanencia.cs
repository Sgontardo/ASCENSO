using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
namespace Ascenso.GestionDeBecas.Domain.Seguimiento;

public sealed partial class SeguimientoAcademico
{
    readonly List<EvaluacionPermanencia> evaluaciones = [];
    ConsecuenciaPropuesta? vigentePropuesta;
    public IReadOnlyList<EvaluacionPermanencia> Evaluaciones => evaluaciones.AsReadOnly();
    public ConsecuenciaPropuesta? PropuestaNueva { get; private set; }
    public ConsecuenciaPropuesta? PropuestaCerrada { get; private set; }
    public EvaluacionPermanencia? EvaluacionVigente => evaluaciones.SingleOrDefault(x => x.ReporteId == Vigente?.Id);

    public void RestaurarPermanencia(IEnumerable<EvaluacionPermanencia> historial, ConsecuenciaPropuesta? propuestaActual, bool discrepancia)
    {
        evaluaciones.AddRange(historial);
        vigentePropuesta = propuestaActual;
        Discrepancia = discrepancia;
    }

    public string? EstadoPropuesta => vigentePropuesta?.Estado;
    bool PuedeReemplazarse => Vigente?.Estado != "Evaluado" || (EvaluacionVigente != null &&
        (vigentePropuesta?.Estado == "Pendiente" || (vigentePropuesta == null &&
            EvaluacionVigente.Consecuencia is null or ConsecuenciaDePermanencia.LlamadoDeAtencion)));

    void CerrarPropuesta()
    {
        PropuestaCerrada = vigentePropuesta?.CerrarPorReemplazo();
        vigentePropuesta = PropuestaNueva = null;
    }

    public void Evaluar(ConfiguracionAcademica config, Guid becario, Guid persona, Guid programa, DateTimeOffset ahora)
    {
        if (Vigente is not { Estado: "Recibido" } r || config.Condiciones.Length == 0 ||
            config.Condiciones.Any(c => !c.Evaluable) ||
            config.Condiciones.All(c => c.Minimo == null && c.Maximo == null && c.ValorEsperado == null &&
                c.Consecuencia == null && c.CampoAcademico == null)) return;

        var resultados = EvaluadorDePermanencia.Evaluar(r, config.Condiciones);
        var severa = EvaluadorDePermanencia.MasSevera(resultados.Where(x => !x.Cumple).Select(x => x.Condicion.Consecuencia));
        var e = new EvaluacionPermanencia(Guid.NewGuid(), Id, r.Id, ahora, resultados, severa, Discrepancia);
        evaluaciones.Add(e);
        versiones[versiones.IndexOf(r)] = r with { Estado = "Evaluado" };
        if (severa is ConsecuenciaDePermanencia.Suspension or ConsecuenciaDePermanencia.Revocacion)
            vigentePropuesta = PropuestaNueva = new(Guid.NewGuid(), Id, "Evaluacion", e.Id, severa.Value, "Pendiente") { PropuestaEn = ahora };
        var d = ContextoDeDecision.Crear(Sistema, "Sistema", ahora, e.Incidencia
            ? "Evaluación con consecuencia sin configurar." : "Evaluación de permanencia.").Valor;
        var h = new HechoDePermanencia(becaId, becario, persona, programa, periodoId, periodo, config.CoordinadorId,
            e.Id, r.Id, PropuestaNueva?.Id, severa?.ToString(), e.Incumplidas, e.Incidencia, Discrepancia, ahora);
        if (e.Resultado == "Cumple") Registrar(new PermanenciaCumplida(Id, d, h));
        else Registrar(new PermanenciaIncumplida(Id, d, h));
        if (severa == ConsecuenciaDePermanencia.LlamadoDeAtencion)
            Registrar(new LlamadoDeAtencionRegistrado(Id, d, h));
    }
}
