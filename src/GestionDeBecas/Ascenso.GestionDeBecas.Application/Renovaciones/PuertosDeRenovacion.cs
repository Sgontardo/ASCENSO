using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Consultas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Renovaciones;

public sealed record IntentoDeReserva(Guid ProgramaId, Guid BecaId, Guid OperacionId, Guid PeriodoId,
    decimal Monto, int Numero, bool AdmiteReserva);
public sealed record RespuestaDeReserva(Guid? ReservaId, string? Incidencia = null, bool Reintentar = false);

public interface IReservaDeRenovacion
{
    Task<RespuestaDeReserva> EjecutarAsync(IntentoDeReserva intento, bool recuperar, CancellationToken ct);
}

public interface IIntentosDeReserva
{
    Task<IntentoDeReserva?> ReclamarAsync(Guid id, DateTimeOffset ahora, CancellationToken ct);
    Task AplazarAsync(IntentoDeReserva intento, string error, DateTimeOffset? siguiente, CancellationToken ct);
}
