namespace Ascenso.Programas.Infrastructure.Persistence.Entities;

/// <summary>
/// HU-31 (CA-31.4, RD-10): constancia de que el costo de una carrera y periodo se usó en un cálculo (oferta,
/// renovación o desembolso). La llenan las HU que calculan con el costo; mientras exista, el costo no se corrige.
/// </summary>
public sealed class UsoDeCosto
{
    public Guid Id { get; set; }
    public Guid UniversidadId { get; set; }
    public Guid CarreraId { get; set; }
    public Guid PeriodoAcademicoId { get; set; }
    public string Origen { get; set; } = string.Empty;
    public Guid OrigenId { get; set; }
    public DateTimeOffset RegistradoEn { get; set; }
}
