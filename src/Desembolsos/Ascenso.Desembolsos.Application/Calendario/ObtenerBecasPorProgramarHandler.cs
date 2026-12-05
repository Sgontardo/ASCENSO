using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Calendario;

public sealed class ObtenerBecasPorProgramarHandler
    : IRequestHandler<ObtenerBecasPorProgramar, Result<IReadOnlyList<BecaPorProgramarDto>>>
{
    private readonly IUsuarioActual _usuario;
    private readonly IConsultaDePeriodo _periodos;
    private readonly ICalendarioDeDesembolsosQueries _queries;

    public ObtenerBecasPorProgramarHandler(
        IUsuarioActual usuario, IConsultaDePeriodo periodos, ICalendarioDeDesembolsosQueries queries)
    {
        _usuario = usuario;
        _periodos = periodos;
        _queries = queries;
    }

    public async Task<Result<IReadOnlyList<BecaPorProgramarDto>>> Handle(
        ObtenerBecasPorProgramar consulta, CancellationToken ct)
    {
        if (!_usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero) || !_usuario.Tiene2FA)
            return Error.AccesoDenegado;

        PeriodoDelCalendario? periodo;
        if (string.IsNullOrWhiteSpace(consulta.Periodo))
        {
            periodo = await _periodos.ObtenerActualAsync(ct);
        }
        else
        {
            var codigo = PeriodoAcademico.Crear(consulta.Periodo);
            if (codigo.EsFallo)
                return Error.Validacion(codigo.Error.Mensaje);
            periodo = await _periodos.ObtenerAsync(codigo.Valor, ct);
        }

        if (periodo is null)
            return Error.NoEncontrado("El periodo indicado no existe en el calendario académico.");

        var becas = await _queries.ObtenerBecasPorProgramarAsync(periodo.Codigo, ct);
        return Result.Exito(becas);
    }
}
