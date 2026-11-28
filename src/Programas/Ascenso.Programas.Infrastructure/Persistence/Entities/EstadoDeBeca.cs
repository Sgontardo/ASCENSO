namespace Ascenso.Programas.Infrastructure.Persistence.Entities;

/// <summary>HU-37: réplica mínima del estado de la beca (es del Área 5), alimentada por sus eventos.</summary>
public sealed class EstadoDeBeca
{
    public Guid BecaId { get; set; }
    public string Estado { get; set; } = "Otorgada";
    public DateTimeOffset ActualizadoEn { get; set; }
}
