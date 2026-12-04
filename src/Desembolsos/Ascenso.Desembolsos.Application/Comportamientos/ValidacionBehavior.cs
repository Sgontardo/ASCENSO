using Ascenso.Desembolsos.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Desembolsos.Application.Comportamientos;

/// <summary>Ejecuta los validadores de FluentValidation y corta la cadena si hay errores (antes de abrir transacción).</summary>
public sealed class ValidacionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull, IRequest<TResponse>
    where TResponse : Result
{
    private readonly IEnumerable<IValidator<TRequest>> _validadores;

    public ValidacionBehavior(IEnumerable<IValidator<TRequest>> validadores) => _validadores = validadores;

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (!_validadores.Any())
            return await next();

        var contexto = new ValidationContext<TRequest>(request);
        var resultados = await Task.WhenAll(
            _validadores.Select(v => v.ValidateAsync(contexto, cancellationToken)));

        var mensajes = resultados
            .SelectMany(r => r.Errors)
            .Select(f => f.ErrorMessage)
            .Distinct()
            .ToArray();

        if (mensajes.Length == 0)
            return await next();

        return ResultadoDeFallo.Crear<TResponse>(Error.Validacion(string.Join(" ", mensajes)));
    }
}
