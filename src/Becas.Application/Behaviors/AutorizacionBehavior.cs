using System.Reflection;
using Becas.Application.Abstractions;
using Becas.Application.Autorizacion;
using Becas.Domain.Programas;
using MediatR;

namespace Becas.Application.Behaviors;

/// <summary>
/// Decorador AOP (primer eslabón del pipeline): exige el tipo de usuario y la verificación en dos pasos
/// que declara el request con <see cref="RequiereTipoDeUsuarioAttribute"/> (RN-12, CA-26.6, CA-27.6).
/// Aplica a comandos y consultas. Un request sin atributo se rechaza (seguro por defecto).
/// </summary>
public sealed class AutorizacionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IUsuarioActual _actual;

    public AutorizacionBehavior(IUsuarioActual actual)
    {
        _actual = actual;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct)
    {
        var requisito = typeof(TRequest).GetCustomAttribute<RequiereTipoDeUsuarioAttribute>(inherit: true);

        if (requisito is null || !requisito.Permite(_actual.Rol) || (requisito.Requiere2FA && !_actual.Tiene2FA))
            return FabricaDeRespuestas.Fallo<TResponse>(ProgramaErrors.AccesoDenegado);

        return await next();
    }
}
