using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;

namespace Ascenso.Postulaciones.Application.Documentos;

public sealed record SolicitudDeAnulacion(string? Justificacion, string? Destino, DateTimeOffset? FechaLimite, uint? Version);
public sealed record AnulacionConfirmada(string Estado, DateTimeOffset? FechaLimite);
public sealed record EstadoDeAnulacion(bool Disponible, string? Motivo);

public interface IAnulacionNoElegible
{
    Task<Result<AnulacionConfirmada>> AnularAsync(Guid id, Guid coordinador, SolicitudDeAnulacion solicitud, CancellationToken ct);
    Task<EstadoDeAnulacion> DisponibilidadAsync(Guid ciclo, CancellationToken ct);
}

public interface IRankingEmitido
{
    Task<bool> ConsultarAsync(Guid ciclo, CancellationToken ct);
}

public interface IEmisionDeRanking
{
    Task<Result<bool>> ReservarAsync(Guid ciclo, Guid programa, IReadOnlyList<Guid> postulaciones, CancellationToken ct);
    Task<bool> RegistrarAsync(Guid evento, Guid ciclo, Guid programa, DateTimeOffset emitidoEn, CancellationToken ct);
}
