using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

namespace Ascenso.GestionDeBecas.Domain.Seguimiento;

public sealed record ConsecuenciaPropuesta(Guid Id, Guid SeguimientoId, string Origen, Guid OrigenId,
    ConsecuenciaDePermanencia Consecuencia, string Estado)
{
    public ConsecuenciaPropuesta CerrarPorReemplazo() =>
        Origen == "Evaluacion" && Estado == "Pendiente"
            ? this with { Estado = "NoAplicable", Justificacion = "Reporte reemplazado" }
            : throw new InvalidOperationException("Propuesta no reemplazable.");

    public DateTimeOffset PropuestaEn { get; init; }
    public ConsecuenciaDePermanencia? ConsecuenciaElegida { get; init; }
    public string? Justificacion { get; init; }
    public DateTimeOffset? DecididaEn { get; init; }
    public Guid? DecididaPor { get; init; }
    internal ConsecuenciaPropuesta Decidir(string estado, ConsecuenciaDePermanencia? elegida, Comun.ContextoDeDecision d)
        => this with { Estado = estado, ConsecuenciaElegida = elegida, Justificacion = d.Justificacion,
            DecididaPor = d.ActorId, DecididaEn = d.Instante };
}
