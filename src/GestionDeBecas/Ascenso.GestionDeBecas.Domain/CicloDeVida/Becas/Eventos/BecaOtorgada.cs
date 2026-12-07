using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;

/// <summary>
/// Publicado cuando nace la beca a partir de <c>OfertaAceptada</c> (docs/ddd/area-5/10, design.md §5).
/// </summary>
public sealed record BecaOtorgada(
    Guid BecaId,
    Guid OfertaId,
    Guid BecarioId,
    Guid PersonaId,
    Guid ProgramaId,
    Guid UniversidadId,
    string Periodo,
    Guid PeriodoAcademicoId,
    Dinero MontoAprobadoDelPeriodo,
    int DuracionEnPeriodos,
    bool CompromisoExigido,
    long VersionDeEstado,
    ContextoDeDecision Decision) : EventoDeDominio(Decision.Instante), IEventoConDecision
{
    public DateTimeOffset Instante => Decision.Instante;
    Guid IEventoConDecision.AgregadoId => BecaId;
}
