using System.Reflection;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Domain.Programas;
using MediatR;

namespace Ascenso.Programas.Application.Behaviors;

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

        // Las cuentas de servicio (rol Integracion) no tienen segundo factor: su credencial es la del cliente en Keycloak.
        var exige2FA = requisito?.Requiere2FA == true && _actual.Rol != TiposDeUsuario.Integracion;
        if (requisito is null || !requisito.Permite(_actual.Rol) || (exige2FA && !_actual.Tiene2FA))
            return FabricaDeRespuestas.Fallo<TResponse>(ProgramaErrors.AccesoDenegado);

        return await next();
    }
}
