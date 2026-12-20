using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using C = Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia;
namespace Ascenso.GestionDeBecas.Domain.Seguimiento;

public record CasoDeConsecuencia(Guid BecarioId, Guid PersonaId, Guid ProgramaId);
public record HechoDeConsecuencia(Guid BecaId, Guid PeriodoAcademicoId, string Periodo, Guid PropuestaId,
    Guid BecarioId, Guid PersonaId, Guid ProgramaId, string Original, string? Elegida, DateTimeOffset Instante);
public abstract record EventoDeConsecuencia(Guid AgregadoId, ContextoDeDecision Decision, HechoDeConsecuencia Contenido)
    : EventoDeDominio(Decision.Instante), IEventoConDecision;
public record ConsecuenciaConfirmada(Guid AgregadoId, ContextoDeDecision Decision, HechoDeConsecuencia Contenido)
    : EventoDeConsecuencia(AgregadoId, Decision, Contenido);
public record ConsecuenciaAjustada(Guid AgregadoId, ContextoDeDecision Decision, HechoDeConsecuencia Contenido)
    : EventoDeConsecuencia(AgregadoId, Decision, Contenido);
public record ConsecuenciaDescartada(Guid AgregadoId, ContextoDeDecision Decision, HechoDeConsecuencia Contenido)
    : EventoDeConsecuencia(AgregadoId, Decision, Contenido);
public record LlamadoPorAjuste(Guid AgregadoId, ContextoDeDecision Decision, HechoDeConsecuencia Contenido)
    : EventoDeConsecuencia(AgregadoId, Decision, Contenido);
