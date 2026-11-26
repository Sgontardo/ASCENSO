using System.Reflection;
using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Application.Comportamientos;

internal static class FabricaDeResultados
{
    public static TResponse CrearFallo<TResponse>(Error error)
    {
        var tipoRespuesta = typeof(TResponse);
        if (tipoRespuesta.IsGenericType && tipoRespuesta.GetGenericTypeDefinition() == typeof(Result<>))
        {
            var tipoValor = tipoRespuesta.GetGenericArguments()[0];
            var metodo = typeof(Result)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(m => m.Name == nameof(Result.Fallo) && m.IsGenericMethodDefinition)
                .MakeGenericMethod(tipoValor);

            return (TResponse)metodo.Invoke(null, new object[] { error })!;
        }

        throw new InvalidOperationException($"Tipo de respuesta no soportado: {tipoRespuesta.Name}");
    }
}
