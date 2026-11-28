using System.Reflection;
using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Application.Behaviors;

/// <summary>
/// Construye un <see cref="Result"/> o <see cref="Result{T}"/> fallido del tipo de respuesta del pipeline.
/// </summary>
internal static class FabricaDeRespuestas
{
    public static TResponse Fallo<TResponse>(Error error)
    {
        if (typeof(TResponse) == typeof(Result))
            return (TResponse)(object)Result.Failure(error);

        if (typeof(TResponse).IsGenericType && typeof(TResponse).GetGenericTypeDefinition() == typeof(Result<>))
        {
            var tipoValor = typeof(TResponse).GetGenericArguments()[0];
            var metodo = typeof(Result)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .First(m => m.Name == nameof(Result.Failure) && m.IsGenericMethod)
                .MakeGenericMethod(tipoValor);

            return (TResponse)metodo.Invoke(null, [error])!;
        }

        throw new InvalidOperationException($"El tipo de respuesta {typeof(TResponse).Name} no es compatible con Result.");
    }
}
