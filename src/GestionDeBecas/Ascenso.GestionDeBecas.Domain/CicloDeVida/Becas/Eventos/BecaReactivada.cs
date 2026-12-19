using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;

public sealed record BecaReactivada(
    Guid BecaId,
    Guid SuspensionId,
    Guid BecarioId,
    Guid PersonaId,
    Guid ProgramaId,
    string PeriodoVigente,
    Guid PeriodoAcademicoId,
    long VersionDeEstado,
    long VersionFinancieraAnterior,
    ContextoDeDecision Decision) : EventoDeDominio(Decision.Instante), IEventoConDecision
{
    public DateTimeOffset Instante => Decision.Instante;
    Guid IEventoConDecision.AgregadoId => BecaId;
}
