using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Comun;
using MediatR;

namespace Ascenso.Postulaciones.Application.Ciclos;

public sealed record CicloParaCierre(Guid Id, Guid ProgramaId, EstadoCiclo Estado, bool Procesado,
    DateTimeOffset LimiteSubsanacion);

public interface IPersistenciaDeCierre
{
    Task<CicloParaCierre?> ObtenerAsync(Guid cicloId, CancellationToken ct);
    Task<IReadOnlyList<Guid>> CiclosPendientesAsync(CancellationToken ct);
    Task<IReadOnlyList<Guid>> PostulacionesPendientesAsync(Guid cicloId, int limite, CancellationToken ct);
    Task ProcesarPostulacionAsync(CicloParaCierre ciclo, Guid postulacionId, CancellationToken ct);
    Task ConfirmarResumenAsync(Guid cicloId, Guid coordinadorId, CancellationToken ct);
}

public interface IColaDeCierres
{
    string? Encolar(Guid cicloId);
}

public sealed class ProcesarCierreDeCiclo(IPersistenciaDeCierre cierre, IProgramasParaCiclos programas)
{
    private const int TamanoLote = 200;

    public async Task EjecutarAsync(Guid cicloId, CancellationToken ct)
    {
        var ciclo = await cierre.ObtenerAsync(cicloId, ct);
        if (ciclo is not { Estado: EstadoCiclo.Cerrado, Procesado: false })
            return;

        while (true)
        {
            var pendientes = await cierre.PostulacionesPendientesAsync(cicloId, TamanoLote, ct);
            if (pendientes.Count == 0) break;

            foreach (var id in pendientes)
                await cierre.ProcesarPostulacionAsync(ciclo, id, ct);
        }

        // Si Programas falla, lo procesado queda confirmado y la siguiente corrida retoma el resumen.
        var programa = await programas.ObtenerAsync(ciclo.ProgramaId, ct);
        if (programa is null || programa.CoordinadorId == Guid.Empty)
            throw new InvalidOperationException("No se pudo identificar al coordinador para el resumen del ciclo.");

        await cierre.ConfirmarResumenAsync(cicloId, programa.CoordinadorId, ct);
    }
}

public sealed record ReprocesarCierreCommand(Guid CicloId) : IRequest<Result<CierreEncolado>>;
public sealed record CierreEncolado(string TrabajoId);

public sealed class ReprocesarCierreHandler(IPersistenciaDeCierre cierre, IColaDeCierres cola)
    : IRequestHandler<ReprocesarCierreCommand, Result<CierreEncolado>>
{
    public async Task<Result<CierreEncolado>> Handle(ReprocesarCierreCommand comando, CancellationToken ct)
    {
        var ciclo = await cierre.ObtenerAsync(comando.CicloId, ct);
        if (ciclo is null)
            return Error.NoEncontrado("Ciclo.NoEncontrado", "No se encontró el ciclo.");
        if (ciclo.Estado != EstadoCiclo.Cerrado)
            return Error.ReglaDeNegocio("Ciclo.NoCerrado", "Solo se procesa el cierre de un ciclo Cerrado.");

        var trabajo = cola.Encolar(ciclo.Id);
        return trabajo is null ? Error.ServicioNoDisponible("Ciclo.PlanificadorNoDisponible", "No se pudo encolar el cierre.")
            : Result.Exito(new CierreEncolado(trabajo));
    }
}
