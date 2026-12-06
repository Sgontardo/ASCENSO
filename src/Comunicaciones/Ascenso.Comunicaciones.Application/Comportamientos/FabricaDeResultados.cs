using System.Reflection;
using Ascenso.Comunicaciones.Domain.Comun;

namespace Ascenso.Comunicaciones.Application.Comportamientos;

/// <summary>
/// Crea un resultado fallido del tipo de respuesta de un request (<see cref="Result"/> o <see cref="Result{T}"/>),
/// para que los behaviors puedan cortar la cadena devolviendo un <see cref="Error"/>.
/// </summary>
internal static class FabricaDeResultados
{
    private static readonly MethodInfo FalloGenerico = typeof(Result)
        .GetMethods(BindingFlags.Public | BindingFlags.Static)
        .Single(m => m.Name == nameof(Result.Fallo) && m.IsGenericMethodDefinition);

    public static TResponse Fallo<TResponse>(Error error)
    {
        if (typeof(TResponse) == typeof(Result))
            return (TResponse)(object)Result.Fallo(error);

        if (typeof(TResponse).IsGenericType && typeof(TResponse).GetGenericTypeDefinition() == typeof(Result<>))
        {
            var tipoDelValor = typeof(TResponse).GetGenericArguments()[0];
            return (TResponse)FalloGenerico.MakeGenericMethod(tipoDelValor).Invoke(null, new object[] { error })!;
        }

        throw new InvalidOperationException(
            $"Los requests del servicio deben responder Result o Result<T>; {typeof(TResponse).Name} no lo es.");
    }
}
