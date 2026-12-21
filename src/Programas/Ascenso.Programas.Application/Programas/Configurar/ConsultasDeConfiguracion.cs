using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Configurar;

/// <summary>Consulta (CQRS): configuración actual del programa, su estado y sus faltantes.</summary>
[RequiereTipoDeUsuario(TiposDeUsuario.Coordinador)]
[RequierePermiso(PermisosDeProgramas.ConfigurarProgramas)]
public sealed record ObtenerConfiguracionQuery(Guid ProgramaId)
    : IRequest<Result<ConfiguracionDelProgramaDto>>, IOperacionDelPrograma;

public sealed class ObtenerConfiguracionHandler : IRequestHandler<ObtenerConfiguracionQuery, Result<ConfiguracionDelProgramaDto>>
{
    private readonly IProgramaRepository _programas;

    public ObtenerConfiguracionHandler(IProgramaRepository programas) => _programas = programas;

    public async Task<Result<ConfiguracionDelProgramaDto>> Handle(ObtenerConfiguracionQuery query, CancellationToken ct)
    {
        var programa = await _programas.ObtenerPorIdAsync(query.ProgramaId, ct);
        return programa is null
            ? Result.Failure<ConfiguracionDelProgramaDto>(ProgramaErrors.NoEncontrado)
            : Result.Success(ConfiguracionDelProgramaDto.Desde(programa));
    }
}

/// <summary>Consulta (CQRS): universidades con convenio Vigente y sus carreras, para asociar al programa (CA-27.2, CA-27.3).</summary>
[RequiereTipoDeUsuario(TiposDeUsuario.Coordinador)]
[RequierePermiso(PermisosDeProgramas.ConfigurarProgramas)]
public sealed record ObtenerUniversidadesElegiblesQuery(Guid ProgramaId)
    : IRequest<Result<IReadOnlyList<UniversidadConConvenioVigente>>>, IOperacionDelPrograma;

public sealed class ObtenerUniversidadesElegiblesHandler
    : IRequestHandler<ObtenerUniversidadesElegiblesQuery, Result<IReadOnlyList<UniversidadConConvenioVigente>>>
{
    private readonly IUniversidadesElegiblesReader _universidades;

    public ObtenerUniversidadesElegiblesHandler(IUniversidadesElegiblesReader universidades) => _universidades = universidades;

    public async Task<Result<IReadOnlyList<UniversidadConConvenioVigente>>> Handle(
        ObtenerUniversidadesElegiblesQuery query, CancellationToken ct)
        => Result.Success(await _universidades.ObtenerAsync(ct));
}
