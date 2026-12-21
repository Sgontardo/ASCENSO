using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Desembolsos;

/// <summary>
/// HU-43: lista de desembolsos Programados que el Administrador financiero puede confirmar, con filtro opcional por
/// fecha programada y programa.
/// </summary>
public sealed record ObtenerDesembolsosProgramados(
    DateOnly? Fecha = null,
    Guid? ProgramaId = null,
    Guid? BecaId = null,
    string? Periodo = null) : IConsulta<IReadOnlyList<DesembolsoProgramadoDto>>;

public sealed class ObtenerDesembolsosProgramadosHandler
    : IRequestHandler<ObtenerDesembolsosProgramados, Result<IReadOnlyList<DesembolsoProgramadoDto>>>
{
    private readonly IUsuarioActual _usuario;
    private readonly IDesembolsosProgramadosQueries _queries;

    public ObtenerDesembolsosProgramadosHandler(IUsuarioActual usuario, IDesembolsosProgramadosQueries queries)
    {
        _usuario = usuario;
        _queries = queries;
    }

    public async Task<Result<IReadOnlyList<DesembolsoProgramadoDto>>> Handle(
        ObtenerDesembolsosProgramados consulta, CancellationToken ct)
    {
        if (!_usuario.TieneRol("Integracion"))
        {
            var acceso = ConfirmacionMapeo.AutorizarAdministradorFinanciero(_usuario);
            if (acceso.EsFallo)
                return Result.Fallo<IReadOnlyList<DesembolsoProgramadoDto>>(acceso.Error);
        }

        if (consulta.ProgramaId == Guid.Empty)
            return Error.Validacion("El identificador del programa no es válido.");
        if (consulta.BecaId == Guid.Empty)
            return Error.Validacion("El identificador de la beca no es válido.");

        PeriodoAcademico? periodo = null;
        if (!string.IsNullOrWhiteSpace(consulta.Periodo))
        {
            var creado = PeriodoAcademico.Crear(consulta.Periodo);
            if (creado.EsFallo)
                return creado.Error;
            periodo = creado.Valor;
        }

        var programados = consulta.BecaId is null && periodo is null
            ? await _queries.ObtenerProgramadosAsync(consulta.Fecha, consulta.ProgramaId, ct)
            : await _queries.ObtenerProgramadosAsync(consulta.Fecha, consulta.ProgramaId, consulta.BecaId, periodo, ct);
        return Result.Exito(programados);
    }
}
