using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using C = Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia;
namespace Ascenso.GestionDeBecas.Domain.Seguimiento;

public sealed partial class SeguimientoAcademico
{
    public ConsecuenciaPropuesta? Decidida { get; private set; }

    public Result ConfirmarConsecuencia(ConsecuenciaPropuesta propuesta, ContextoDeDecision decision, CasoDeConsecuencia caso)
        => Resolver(propuesta, "Confirmada", propuesta.Consecuencia, decision, caso);

    public Result AjustarConsecuencia(ConsecuenciaPropuesta propuesta, C nueva, IReadOnlyCollection<C> permitidas,
        ContextoDeDecision decision, CasoDeConsecuencia caso)
        => nueva == propuesta.Consecuencia || !Enum.IsDefined(nueva) || !permitidas.Contains(nueva)
            ? Error.Validacion("Elija otra consecuencia configurada en el programa.")
            : Resolver(propuesta, "Ajustada", nueva, decision, caso);

    public Result DescartarConsecuencia(ConsecuenciaPropuesta propuesta, ContextoDeDecision decision, CasoDeConsecuencia caso)
        => Resolver(propuesta, "Descartada", null, decision, caso);

    public Result CerrarConsecuenciaNoAplicable(ConsecuenciaPropuesta propuesta, ContextoDeDecision decision)
        => Resolver(propuesta, "NoAplicable", null, decision, null);

    Result Resolver(ConsecuenciaPropuesta p, string estado, C? elegida, ContextoDeDecision d, CasoDeConsecuencia? caso)
    {
        if (d is null) return ContextoDeDecisionErrors.JustificacionRequerida;
        if (p.SeguimientoId != Id || p.Estado != "Pendiente" || Decidida != null)
            return Error.Conflicto("La propuesta ya no está pendiente en este seguimiento.");
        Decidida = vigentePropuesta = p.Decidir(estado, elegida, d);
        if (caso == null) return Result.Exito();
        var hecho = new HechoDeConsecuencia(becaId, periodoId, periodo, p.Id, caso.BecarioId, caso.PersonaId,
            caso.ProgramaId, p.Consecuencia.ToString(), elegida?.ToString(), d.Instante);
        Registrar(estado switch
        {
            "Confirmada" => new ConsecuenciaConfirmada(Id, d, hecho),
            "Ajustada" => new ConsecuenciaAjustada(Id, d, hecho),
            _ => new ConsecuenciaDescartada(Id, d, hecho)
        });
        if (elegida == C.LlamadoDeAtencion) Registrar(new LlamadoPorAjuste(Id, d, hecho));
        return Result.Exito();
    }
}
