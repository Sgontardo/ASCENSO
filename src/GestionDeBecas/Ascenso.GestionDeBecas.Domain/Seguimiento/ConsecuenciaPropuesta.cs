using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

namespace Ascenso.GestionDeBecas.Domain.Seguimiento;

public sealed record ConsecuenciaPropuesta(Guid Id, Guid SeguimientoId, string Origen, Guid OrigenId,
    ConsecuenciaDePermanencia Consecuencia, string Estado)
{
    public DateTimeOffset PropuestaEn { get; init; }
    public ConsecuenciaDePermanencia? ConsecuenciaElegida { get; init; }
    public string? Justificacion { get; init; }
    public DateTimeOffset? DecididaEn { get; init; }
    public Guid? DecididaPor { get; init; }
}
