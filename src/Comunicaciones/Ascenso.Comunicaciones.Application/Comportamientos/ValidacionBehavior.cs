using Ascenso.Comunicaciones.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Comunicaciones.Application.Comportamientos;

/// <summary>
/// Aspecto (AOP) de validación de datos de entrada con FluentValidation. Las reglas del negocio no van aquí:
/// las protege el agregado.
/// </summary>
public sealed class ValidacionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IEnumerable<IValidator<TRequest>> _validadores;

    public ValidacionBehavior(IEnumerable<IValidator<TRequest>> validadores) => _validadores = validadores;

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (!_validadores.Any())
            return await next();

        var contexto = new ValidationContext<TRequest>(request);
        var resultados = await Task.WhenAll(_validadores.Select(v => v.ValidateAsync(contexto, ct)));
        var fallas = resultados.SelectMany(r => r.Errors).Where(f => f is not null).ToList();

        if (fallas.Count == 0)
            return await next();

        var descripcion = string.Join(" ", fallas.Select(f => f.ErrorMessage).Distinct());
        // Si el validador declara el código Validacion.* del error que ya usaba el servicio, se conserva (mismo
        // contrato para el portal); si no, el genérico Validacion.Datos.
        var codigo = fallas.Select(f => f.ErrorCode).FirstOrDefault(c => c?.StartsWith("Validacion.", StringComparison.Ordinal) == true);
        return FabricaDeResultados.Fallo<TResponse>(codigo is null ? Error.Validacion(descripcion) : new Error(codigo, descripcion));
    }
}
