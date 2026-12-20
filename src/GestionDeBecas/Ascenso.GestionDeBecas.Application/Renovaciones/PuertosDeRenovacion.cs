using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Consultas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Renovaciones;

public sealed record IntentoDeReserva(Guid ProgramaId, Guid BecaId, Guid OrigenId, Guid OperacionId, Guid PeriodoId,
    decimal Monto, int Numero, bool AdmiteReserva);
public sealed record RespuestaDeReserva(Guid? ReservaId, string? Incidencia = null, bool Reintentar = false, decimal? Disponible = null);

public interface IReservaDeRenovacion
{
    Task<RespuestaDeReserva> EjecutarAsync(IntentoDeReserva intento, bool recuperar, CancellationToken ct);
}

public interface IIntentosDeReserva
{
    Task<IntentoDeReserva?> ReclamarAsync(Guid id, DateTimeOffset ahora, CancellationToken ct);
    Task<bool> VigenteAsync(IntentoDeReserva intento, CancellationToken ct);
    Task InformarAsync(IntentoDeReserva intento, decimal disponible, DateTimeOffset ahora, CancellationToken ct);
    Task AplazarAsync(IntentoDeReserva intento, string error, DateTimeOffset? siguiente, CancellationToken ct);
}

public interface IAccesoRenovaciones : Seguimiento.IAccesoConsecuencias;
public interface ILiberarRenovacion
{
    Task IntentarAsync(Guid id, CancellationToken ct);
}
public record Candidata(Guid Id, Guid BecaId, Guid Programa, Guid Persona, Guid Universidad);
public record Hito(string Evento, DateTimeOffset Fecha);
public record Cifras(decimal? Disponible, DateTimeOffset? ConsultadoEn);
public interface ILecturaRenovaciones
{
    Task<Candidata[]> Pendientes(CancellationToken ct);
    Task<Hito[]> Historial(Guid beca, CancellationToken ct);
    Task<Cifras> UltimasCifras(Guid programa, CancellationToken ct);
    Task<EvaluacionAcademicaVigente?> Evaluar(Beca beca, ContextoDeRenovacion? respaldo, CancellationToken ct);
    Task Reintentar(Guid id, DateTimeOffset ahora, CancellationToken ct);
}
