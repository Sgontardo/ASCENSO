using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;

public sealed record BecaSuspendida(
    Guid BecaId,
    Guid SuspensionId,
    Guid BecarioId,
    Guid PersonaId,
    Guid ProgramaId,
    TipoDeSuspension Tipo,
    string Motivo,
    string AccionEsperada,
    DateOnly? FechaDeRevision,
    bool RevisionIndefinida,
    long VersionDeEstado,
    long VersionFinancieraAnterior,
    ContextoDeDecision Decision) : EventoDeDominio(Decision.Instante), IEventoConDecision
{
    public DateTimeOffset Instante => Decision.Instante;
    Guid IEventoConDecision.AgregadoId => BecaId;
}
