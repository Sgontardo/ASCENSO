using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;

public abstract record EventoDePausa(Guid SolicitudId, Guid BecaId, Guid BecarioId, Guid PersonaId,
    Guid ProgramaId, Guid CoordinadorId, DateOnly Inicio, DateOnly Fin, ContextoDeDecision Decision)
    : EventoDeDominio(Decision.Instante), IEventoConDecision
{
    Guid IEventoConDecision.AgregadoId => BecaId;
    public DateTimeOffset Instante => Decision.Instante;
}

public sealed record PausaSolicitada(Guid SolicitudId, Guid BecaId, Guid BecarioId, Guid PersonaId,
    Guid ProgramaId, Guid CoordinadorId, DateOnly Inicio, DateOnly Fin, bool Urgente, ContextoDeDecision Decision)
    : EventoDePausa(SolicitudId, BecaId, BecarioId, PersonaId, ProgramaId, CoordinadorId, Inicio, Fin, Decision);

public sealed record SolicitudDePausaRetirada(Guid SolicitudId, Guid BecaId, Guid BecarioId, Guid PersonaId,
    Guid ProgramaId, Guid CoordinadorId, DateOnly Inicio, DateOnly Fin, ContextoDeDecision Decision)
    : EventoDePausa(SolicitudId, BecaId, BecarioId, PersonaId, ProgramaId, CoordinadorId, Inicio, Fin, Decision);

public sealed record PausaAprobada(Guid SolicitudId, Guid BecaId, Guid BecarioId, Guid PersonaId,
    Guid ProgramaId, Guid CoordinadorId, DateOnly Inicio, DateOnly Fin, ContextoDeDecision Decision)
    : EventoDePausa(SolicitudId, BecaId, BecarioId, PersonaId, ProgramaId, CoordinadorId, Inicio, Fin, Decision);

public sealed record PausaRechazada(Guid SolicitudId, Guid BecaId, Guid BecarioId, Guid PersonaId,
    Guid ProgramaId, Guid CoordinadorId, DateOnly Inicio, DateOnly Fin, string Motivo, ContextoDeDecision Decision)
    : EventoDePausa(SolicitudId, BecaId, BecarioId, PersonaId, ProgramaId, CoordinadorId, Inicio, Fin, Decision);

public sealed record PausaNoAplicada(Guid SolicitudId, Guid BecaId, Guid BecarioId, Guid PersonaId,
    Guid ProgramaId, Guid CoordinadorId, DateOnly Inicio, DateOnly Fin, string Causa, ContextoDeDecision Decision)
    : EventoDePausa(SolicitudId, BecaId, BecarioId, PersonaId, ProgramaId, CoordinadorId, Inicio, Fin, Decision);
