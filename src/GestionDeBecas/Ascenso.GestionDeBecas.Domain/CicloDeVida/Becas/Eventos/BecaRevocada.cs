using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;

public sealed record BecaRevocada(
    Guid BecaId,
    Guid? SuspensionId,
    Guid BecarioId,
    Guid PersonaId,
    Guid ProgramaId,
    EstadoBeca EstadoAnterior,
    CausaDeRevocacion Causa,
    string Motivo,
    Guid PeriodoAcademicoId,
    long VersionDeEstado,
    long VersionFinancieraAnterior,
    ContextoDeDecision Decision) : EventoDeDominio(Decision.Instante), IEventoConDecision
{
    public DateTimeOffset Instante => Decision.Instante;
    Guid IEventoConDecision.AgregadoId => BecaId;
}
