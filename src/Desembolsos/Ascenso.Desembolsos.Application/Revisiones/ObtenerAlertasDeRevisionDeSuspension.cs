using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Revisiones;

public interface IAlcanceDeAlertasDeRevision
{
    Task<Result<IReadOnlyCollection<Guid>>> Obtener(UsuarioId usuario, CancellationToken ct);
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

        var programas = await alcance.Obtener(usuario.UsuarioId, ct);
        if (programas.EsFallo)
            return programas.Error;

        if (programas.Valor.Count == 0)
            return Result.Exito<IReadOnlyList<AlertaDeRevisionDto>>([]);

        return Result.Exito(await consultas.AlertasVigentes(programas.Valor, ct));
    }
}
