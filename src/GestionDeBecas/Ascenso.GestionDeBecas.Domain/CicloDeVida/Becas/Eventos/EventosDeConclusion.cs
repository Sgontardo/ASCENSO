using Ascenso.GestionDeBecas.Domain.Comun;
namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;

public abstract record EventoDeConclusion(Guid BecaId, ContextoDeDecision Decision)
    : EventoDeDominio(Decision.Instante), IEventoConDecision
{
    Guid IEventoConDecision.AgregadoId => BecaId;
    public DateTimeOffset Instante => Decision.Instante;
}

public sealed record BecaConcluida(Guid BecaId, Guid BecarioId, Guid PersonaId, Guid ProgramaId,
    string Periodo, Guid PeriodoAcademicoId, CausaDeConclusion Causa, long VersionDeEstado,
    long VersionFinancieraAnterior, ContextoDeDecision Decision) : EventoDeConclusion(BecaId, Decision);

public sealed record RenovacionNoSolicitada(Guid BecaId, Guid BecarioId, Guid PersonaId, Guid ProgramaId,
    string Periodo, Guid PeriodoAcademicoId, ContextoDeDecision Decision) : EventoDeConclusion(BecaId, Decision);

public sealed record SolicitudTardiaAutorizada(Guid BecaId, Guid ProgramaId, DateTimeOffset Plazo, ContextoDeDecision Decision)
    : EventoDeConclusion(BecaId, Decision);
