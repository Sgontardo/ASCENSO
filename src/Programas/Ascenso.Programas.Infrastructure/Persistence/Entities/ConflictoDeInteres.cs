namespace Ascenso.Programas.Infrastructure.Persistence.Entities;

/// <summary>HU-38 (RN-02): réplica de un conflicto de interés declarado en el Área 7 (HU-79).</summary>
public sealed class ConflictoDeInteres
{
    public Guid Id { get; set; }
    public Guid DeclaranteId { get; set; }
    public Guid PersonaId { get; set; }
    public DateTimeOffset RecibidoEn { get; set; }
}
