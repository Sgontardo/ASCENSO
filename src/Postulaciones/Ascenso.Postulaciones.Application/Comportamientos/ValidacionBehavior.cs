using Ascenso.Postulaciones.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Postulaciones.Application.Comportamientos;

public sealed class ValidacionBehavior<TRequest, TResponse>(
    IEnumerable<IValidator<TRequest>> validadores)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!validadores.Any())
            return await next();

        var contexto = new ValidationContext<TRequest>(request);
        var resultados = await Task.WhenAll(validadores.Select(v => v.ValidateAsync(contexto, cancellationToken)));
        var fallos = resultados
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .ToList();

        if (fallos.Count == 0)
            return await next();

        var detalles = fallos
            .GroupBy(f => f.PropertyName)
            .ToDictionary(
                g => string.IsNullOrWhiteSpace(g.Key) ? "general" : g.Key,
                g => g.Select(f => f.ErrorMessage).Distinct().ToArray());

        var error = Error.Validacion(
            "Validacion.CamposInvalidos",
            "Uno o más campos son inválidos o están incompletos.",
            detalles);

        return FabricaDeResultados.CrearFallo<TResponse>(error);
    }
}
