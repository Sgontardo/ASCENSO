using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;

public sealed record RenovacionSolicitada(Guid RenovacionId, Guid BecaId, Guid BecarioId, Guid PersonaId,
    Guid ProgramaId, string Periodo, Guid PeriodoAcademicoId, Dinero? MontoSolicitado, ContextoDeDecision Decision, Guid? CoordinadorId = null)
    : EventoDeDominio(Decision.Instante), IEventoConDecision
{
    public DateTimeOffset Instante => Decision.Instante;
    Guid IEventoConDecision.AgregadoId => BecaId;
}

public sealed record RenovacionAprobada(Guid RenovacionId, Guid BecaId, Guid BecarioId, Guid PersonaId,
    Guid ProgramaId, string Periodo, Guid PeriodoAcademicoId, ContextoDeDecision Decision)
    : EventoDeDominio(Decision.Instante), IEventoConDecision
{
    public DateTimeOffset Instante => Decision.Instante;
    Guid IEventoConDecision.AgregadoId => BecaId;
}

public sealed record BecaRenovada(Guid BecaId, Guid BecarioId, Guid PersonaId, Guid ProgramaId, Guid UniversidadId,
    string Periodo, Guid PeriodoAcademicoId, Dinero MontoAprobadoDelPeriodo, bool CompromisoExigido,
    long VersionDeEstado, ContextoDeDecision Decision) : EventoDeDominio(Decision.Instante), IEventoConDecision
{
    public DateTimeOffset Instante => Decision.Instante;
    Guid IEventoConDecision.AgregadoId => BecaId;
}

public abstract record ResultadoPresupuestario(Renovacion Solicitud, Guid BecaId, Guid ProgramaId,
    ContextoDeDecision Decision) : EventoDeDominio(Decision.Instante), IEventoConDecision
{
    Guid IEventoConDecision.AgregadoId => BecaId;
}

public sealed record PresupuestoReservado(Renovacion Solicitud, Guid BecaId, Guid ProgramaId,
    ContextoDeDecision Decision) : ResultadoPresupuestario(Solicitud, BecaId, ProgramaId, Decision);

public sealed record ReservaDePresupuestoRechazada(Renovacion Solicitud, Guid BecaId, Guid ProgramaId,
    ContextoDeDecision Decision) : ResultadoPresupuestario(Solicitud, BecaId, ProgramaId, Decision);

public sealed record RenovacionRechazada(Guid RenovacionId, Guid BecaId, Guid BecarioId, Guid PersonaId,
    Guid ProgramaId, string Periodo, Guid PeriodoAcademicoId, string Motivo, ContextoDeDecision Decision)
    : EventoDeDominio(Decision.Instante), IEventoConDecision
{
    public DateTimeOffset Instante => Decision.Instante;
    Guid IEventoConDecision.AgregadoId => BecaId;
}
