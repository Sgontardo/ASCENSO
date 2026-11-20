using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using MediatR;

namespace Ascenso.Evaluacion.Application.Comportamientos;

/// <summary>
/// Aspecto (AOP) de autorización por alcance: un request sobre un programa solo se ejecuta si el programa
/// está a cargo del usuario actual (CA-14.5). Complementa la política de rol y 2FA de la API (D-A2-06).
/// </summary>
public sealed class AlcanceDelProgramaBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IUsuarioActual _usuario;

    public AlcanceDelProgramaBehavior(IUsuarioActual usuario) => _usuario = usuario;

    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (request is IRequiereProgramaACargo sobrePrograma &&
            !_usuario.ProgramasACargo.Contains(new ProgramaId(sobrePrograma.ProgramaId)))
        {
            return Task.FromResult(FabricaDeResultados.Fallo<TResponse>(Error.AccesoDenegado));
        }

        return next();
    }
}
