using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using MediatR;

namespace Ascenso.Postulaciones.Application.Postulantes.Consultas;

public sealed record ListarUniversidadesQuery : IConsulta<IReadOnlyList<UniversidadConvenioDto>>;

public sealed class ListarUniversidadesQueryHandler(IConvenios convenios)
    : IRequestHandler<ListarUniversidadesQuery, Result<IReadOnlyList<UniversidadConvenioDto>>>
{
    public async Task<Result<IReadOnlyList<UniversidadConvenioDto>>> Handle(
        ListarUniversidadesQuery request,
        CancellationToken cancellationToken)
    {
        try
        {
            var lista = await convenios.UniversidadesConConvenioVigenteAsync(cancellationToken);
            var vigentes = lista
                .Where(u => string.Equals(u.EstadoConvenio, "Vigente", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            return Result.Exito<IReadOnlyList<UniversidadConvenioDto>>(vigentes);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            return Error.ServicioNoDisponible(
                "Area3.NoDisponible",
                "El servicio de convenios académicos no está disponible en este momento.");
        }
    }
}

public sealed record ListarCarrerasQuery(Guid UniversidadId) : IConsulta<IReadOnlyList<CarreraElegibleDto>>;

public sealed class ListarCarrerasQueryHandler(IConvenios convenios)
    : IRequestHandler<ListarCarrerasQuery, Result<IReadOnlyList<CarreraElegibleDto>>>
{
    public async Task<Result<IReadOnlyList<CarreraElegibleDto>>> Handle(
        ListarCarrerasQuery request,
        CancellationToken cancellationToken)
    {
        try
        {
            var carreras = await convenios.CarrerasElegiblesAsync(request.UniversidadId, cancellationToken);
            if (carreras is null)
                return Error.NoEncontrado("Universidad.NoEncontrada", "No se encontró la universidad o no tiene convenio vigente.");

            return Result.Exito(carreras);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            return Error.ServicioNoDisponible(
                "Area3.NoDisponible",
                "El servicio de convenios académicos no está disponible en este momento.");
        }
    }
}
