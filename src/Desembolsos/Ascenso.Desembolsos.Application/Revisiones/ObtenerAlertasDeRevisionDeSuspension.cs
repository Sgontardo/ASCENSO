using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Revisiones;

public readonly record struct AlcanceDeAlertas(bool Todos, IReadOnlyCollection<Guid> Programas);

public interface IAlcanceDeAlertasDeRevision
{
    Task<Result<IReadOnlyCollection<Guid>>> Obtener(UsuarioId usuario, CancellationToken ct);
}

public interface IAlcanceDeAlertasGlobal : IAlcanceDeAlertasDeRevision
{
    Task<Result<AlcanceDeAlertas>> ObtenerAlcance(UsuarioId usuario, CancellationToken ct);
}

public sealed record ObtenerAlertasDeRevisionDeSuspension : IRequest<Result<IReadOnlyList<AlertaDeRevisionDto>>>;

public sealed class ObtenerAlertasDeRevisionDeSuspensionHandler(IUsuarioActual usuario,
    IAlcanceDeAlertasDeRevision alcance, IRevisionesDeSuspensionQueries consultas)
    : IRequestHandler<ObtenerAlertasDeRevisionDeSuspension, Result<IReadOnlyList<AlertaDeRevisionDto>>>
{
    public async Task<Result<IReadOnlyList<AlertaDeRevisionDto>>> Handle(
        ObtenerAlertasDeRevisionDeSuspension consulta, CancellationToken ct)
    {
        if (!usuario.TieneRol("Coordinador") || !usuario.Tiene2FA || usuario.UsuarioId.Valor == Guid.Empty)
            return Error.AccesoDenegado;

        Result<AlcanceDeAlertas> resultado;
        if (alcance is IAlcanceDeAlertasGlobal global)
        {
            resultado = await global.ObtenerAlcance(usuario.UsuarioId, ct);
        }
        else
        {
            var programas = await alcance.Obtener(usuario.UsuarioId, ct);
            resultado = programas.EsFallo
                ? programas.Error
                : Result.Exito(new AlcanceDeAlertas(false, programas.Valor));
        }

        if (resultado.EsFallo)
            return resultado.Error;

        if (resultado.Valor.Todos)
            return Result.Exito(await consultas.AlertasVigentesTodas(ct));

        if (resultado.Valor.Programas.Count == 0)
            return Result.Exito<IReadOnlyList<AlertaDeRevisionDto>>([]);

        return Result.Exito(await consultas.AlertasVigentes(resultado.Valor.Programas, ct));
    }
}
