using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas;
using MediatR;

namespace Ascenso.Programas.Application.Behaviors;

/// <summary>
/// Decorador AOP (después de la autorización): para un <see cref="IOperacionDelPrograma"/> verifica que el
/// programa exista y que, si el usuario es Coordinador, sea su responsable (CA-26.5, CA-27.6, HU-26 FA-6).
/// Un usuario PersonalInterno se valida contra el alcance dinámico de <see cref="IAutorizacion"/> (I-T4).
/// La Dirección y Finanzas no tienen alcance por programa.
/// </summary>
public sealed class AlcanceDelProgramaBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IUsuarioActual _actual;
    private readonly IProgramaRepository _programas;
    private readonly IAutorizacion? _autorizacion;

    public AlcanceDelProgramaBehavior(IUsuarioActual actual, IProgramaRepository programas, IAutorizacion? autorizacion = null)
    {
        _actual = actual;
        _programas = programas;
        _autorizacion = autorizacion;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct)
    {
        if (request is not IOperacionDelPrograma operacion)
            return await next();

        var programa = await _programas.ObtenerPorIdAsync(operacion.ProgramaId, ct);
        if (programa is null)
            return FabricaDeRespuestas.Fallo<TResponse>(ProgramaErrors.NoEncontrado);

        var esCoordinador = string.Equals(_actual.Rol, TiposDeUsuario.Coordinador, StringComparison.OrdinalIgnoreCase);
        if (esCoordinador && !programa.EsResponsable(_actual.UsuarioId))
            return FabricaDeRespuestas.Fallo<TResponse>(ProgramaErrors.AccesoDenegado);

        var esPersonalInterno = string.Equals(_actual.Rol, TiposDeUsuario.PersonalInterno, StringComparison.OrdinalIgnoreCase);
        if (esPersonalInterno && _autorizacion is not null)
        {
            var contexto = await _autorizacion.ObtenerContextoAsync(_actual.UsuarioId, ct);
            if (contexto is null)
                return FabricaDeRespuestas.Fallo<TResponse>(AutorizacionErrors.NoDisponible);
            if (!contexto.Activo || !contexto.TieneAccesoAlPrograma(operacion.ProgramaId))
                return FabricaDeRespuestas.Fallo<TResponse>(ProgramaErrors.AccesoDenegado);
        }

        return await next();
    }
}
