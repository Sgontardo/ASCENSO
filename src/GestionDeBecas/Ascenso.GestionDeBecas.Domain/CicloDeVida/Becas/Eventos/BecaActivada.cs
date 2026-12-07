using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;

/// <summary>
/// Publicado cuando la beca pasa de <c>Otorgada</c> a <c>Activa</c>, ya sea de inmediato (programa sin compromiso)
/// o al recibir <c>CompromisoAprobado</c> (docs/ddd/area-5/10, design.md §5).
/// </summary>
public sealed record BecaActivada(
    Guid BecaId,
    Guid BecarioId,
    Guid PersonaId,
    Guid ProgramaId,
    Guid UniversidadId,
    string Periodo,
    Guid PeriodoAcademicoId,
    Dinero MontoAprobadoDelPeriodo,
    bool CompromisoExigido,
    long VersionDeEstado,
    ContextoDeDecision Decision) : EventoDeDominio(Decision.Instante), IEventoConDecision
{
    public DateTimeOffset Instante => Decision.Instante;
    Guid IEventoConDecision.AgregadoId => BecaId;
}
