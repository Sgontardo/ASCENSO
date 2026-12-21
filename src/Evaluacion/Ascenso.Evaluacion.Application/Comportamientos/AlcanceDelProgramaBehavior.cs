using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using MediatR;

namespace Ascenso.Evaluacion.Application.Comportamientos;

/// <summary>
/// Aspecto (AOP) de autorización por alcance: un request sobre un programa solo se ejecuta si el programa
/// está en el alcance vigente del usuario actual (CA-14.5). Con <see cref="IAutorizacion"/> el alcance se consulta
/// dinámicamente en cada operación (I-T4); sin ella mantiene el respaldo por los programas del JWT para las
/// pruebas y la transición.
/// </summary>
public sealed class AlcanceDelProgramaBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IUsuarioActual _usuario;
    private readonly IAutorizacion? _autorizacion;

    public AlcanceDelProgramaBehavior(IUsuarioActual usuario, IAutorizacion? autorizacion = null)
    {
        _usuario = usuario;
        _autorizacion = autorizacion;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (request is not IRequiereProgramaACargo sobrePrograma)
            return await next();

        if (string.Equals(_usuario.Rol, "Sistema", StringComparison.Ordinal))
            return await next();

        if (_autorizacion is not null)
        {
            var contexto = await _autorizacion.ObtenerContextoAsync(_usuario.Id.Valor, ct);
            if (contexto is null)
                return FabricaDeResultados.Fallo<TResponse>(Error.AutorizacionNoDisponible);

            if (!contexto.Activo || !contexto.TieneAccesoAlPrograma(sobrePrograma.ProgramaId))
                return FabricaDeResultados.Fallo<TResponse>(Error.AccesoDenegado);

            return await next();
        }

        if (!_usuario.ProgramasACargo.Contains(new ProgramaId(sobrePrograma.ProgramaId)))
            return FabricaDeResultados.Fallo<TResponse>(Error.AccesoDenegado);

        return await next();
    }
}
