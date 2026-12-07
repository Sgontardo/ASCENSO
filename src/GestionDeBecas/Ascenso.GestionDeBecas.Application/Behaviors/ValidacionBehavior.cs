using System.Reflection;
using Ascenso.GestionDeBecas.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Behaviors;

/// <summary>
/// Ejecuta los validadores de FluentValidation antes de abrir una transacción y traduce los fallos
/// a <see cref="Result"/> o <see cref="Result{T}"/> con <see cref="Error.Validacion"/>.
/// </summary>
public sealed class ValidacionBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validadores)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    private static readonly MethodInfo MetodoFalloGenerico = typeof(Result)
        .GetMethods(BindingFlags.Public | BindingFlags.Static)
        .Single(m => m.Name == nameof(Result.Fallo) && m.IsGenericMethodDefinition);

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var lista = validadores as IReadOnlyCollection<IValidator<TRequest>> ?? validadores.ToArray();
        if (lista.Count == 0)
            return await next();

        var contexto = new ValidationContext<TRequest>(request);
        var resultados = await Task.WhenAll(lista.Select(v => v.ValidateAsync(contexto, cancellationToken)));
        var errores = resultados
            .SelectMany(r => r.Errors)
            .Where(e => e is not null)
            .Select(e => e.ErrorMessage)
            .Distinct()
            .ToArray();

        if (errores.Length == 0)
            return await next();

        var error = Error.Validacion(string.Join(" ", errores));
        return CrearRespuestaFallida(error);
    }

    private static TResponse CrearRespuestaFallida(Error error)
    {
        var tipoRespuesta = typeof(TResponse);
        if (tipoRespuesta == typeof(Result))
            return (TResponse)Result.Fallo(error);

        if (tipoRespuesta.IsGenericType && tipoRespuesta.GetGenericTypeDefinition() == typeof(Result<>))
        {
            var tipoValor = tipoRespuesta.GetGenericArguments()[0];
            return (TResponse)MetodoFalloGenerico.MakeGenericMethod(tipoValor).Invoke(null, [error])!;
        }

        throw new InvalidOperationException($"Tipo de respuesta '{tipoRespuesta.Name}' no soportado por ValidacionBehavior.");
    }
}
