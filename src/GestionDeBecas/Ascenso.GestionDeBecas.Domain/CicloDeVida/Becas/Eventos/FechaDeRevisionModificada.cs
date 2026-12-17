using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;

public sealed record FechaDeRevisionModificada(Guid BecaId, Guid SuspensionId, Guid ProgramaId, DateOnly NuevaFecha,
    long VersionDeEstado, ContextoDeDecision Decision) : EventoDeDominio(Decision.Instante), IEventoConDecision
{
    public DateTimeOffset Instante => Decision.Instante;
    Guid IEventoConDecision.AgregadoId => BecaId;
}
