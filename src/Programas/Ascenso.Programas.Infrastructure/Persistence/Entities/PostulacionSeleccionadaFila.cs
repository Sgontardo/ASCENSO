using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Domain.Ofertas;

namespace Ascenso.Programas.Infrastructure.Persistence.Entities;

/// <summary>HU-34: fila de la bandeja de postulaciones seleccionadas o propuestas (modelo de lectura).</summary>
public sealed class PostulacionSeleccionadaFila
{
    public Guid PostulacionId { get; set; }
    public Guid CicloId { get; set; }
    public Guid ProgramaId { get; set; }
    public Guid PostulanteId { get; set; }
    public string NombreDelPostulante { get; set; } = string.Empty;
    public string Identificacion { get; set; } = string.Empty;
    public Guid UniversidadId { get; set; }
    public Guid CarreraId { get; set; }
    public Guid PeriodoAcademicoId { get; set; }
    public OrigenDeOferta Origen { get; set; }
    public bool TieneDiscrepancia { get; set; }
    public DateTimeOffset RecibidaEn { get; set; }

    /// <summary>Cuándo se atendió (oferta emitida o rechazada por doble beneficio); null mientras está en la bandeja.</summary>
    public DateTimeOffset? AtendidaEn { get; set; }

    public PostulacionSeleccionada ADto() => new(PostulacionId, CicloId, ProgramaId, PostulanteId, NombreDelPostulante, Identificacion,
        UniversidadId, CarreraId, PeriodoAcademicoId, Origen, TieneDiscrepancia);
}
