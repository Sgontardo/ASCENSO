namespace Ascenso.Postulaciones.Application.Documentos;

public sealed record CicloPendienteDeCompletitud(Guid Id, Guid ProgramaId);

public interface IPersistenciaDeCompletitud
{
    Task<IReadOnlyList<CicloPendienteDeCompletitud>> CiclosVencidosAsync(DateTimeOffset ahora, CancellationToken ct);
    Task<IReadOnlyList<Guid>> PendientesAsync(Guid? ciclo, DateTimeOffset ahora, int lote, CancellationToken ct);
    Task ResolverAsync(Guid postulacion, bool plazoPropio, CancellationToken ct);
    Task ConfirmarResumenAsync(Guid ciclo, Guid coordinador, CancellationToken ct);
}
