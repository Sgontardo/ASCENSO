using System.Reflection;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Application.Comportamientos;

internal static class ResultadoDeFallo
{
    private static readonly MethodInfo FalloGenerico = typeof(Result)
        .GetMethods(BindingFlags.Public | BindingFlags.Static)
        .Single(m => m.Name == nameof(Result.Fallo) && m.IsGenericMethodDefinition);

    public static TResponse Crear<TResponse>(Error error) where TResponse : Result
    {
        if (typeof(TResponse) == typeof(Result))
            return (TResponse)(object)Result.Fallo(error);

        var tipoValor = typeof(TResponse).GetGenericArguments()[0];
        return (TResponse)FalloGenerico.MakeGenericMethod(tipoValor).Invoke(null, new object[] { error })!;
    }
}
