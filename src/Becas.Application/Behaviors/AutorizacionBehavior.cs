using System.Reflection;
using Becas.Application.Abstractions;
using Becas.Domain.Programas;
using Becas.Domain.Shared;
using MediatR;

namespace Becas.Application.Behaviors;

/// <summary>
/// Decorador de autorización que exige rol Dirección y 2FA para todo comando que modifique estado (2.5.1, RN-12).
/// </summary>
public sealed class AutorizacionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICommand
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
        var esDireccion = string.Equals(_actual.Rol, "Direccion", StringComparison.OrdinalIgnoreCase);

        if (!esDireccion || !_actual.Tiene2FA)
        {
            return CrearRespuestaFallo(ProgramaErrors.AccesoDenegado);
        }

        return await next();
    }

    private static TResponse CrearRespuestaFallo(Error error)
    {
        if (typeof(TResponse) == typeof(Result))
        {
            return (TResponse)(object)Result.Failure(error);
        }

        if (typeof(TResponse).IsGenericType &&
            typeof(TResponse).GetGenericTypeDefinition() == typeof(Result<>))
        {
            var tipoValor = typeof(TResponse).GetGenericArguments()[0];
            var metodo = typeof(Result)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .First(m => m.Name == nameof(Result.Failure) && m.IsGenericMethod)
                .MakeGenericMethod(tipoValor);

            return (TResponse)metodo.Invoke(null, new object[] { error })!;
        }

        throw new InvalidOperationException($"El tipo de respuesta {typeof(TResponse).Name} no es compatible con Result.");
    }
}
