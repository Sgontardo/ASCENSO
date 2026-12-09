using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Consultas;

/// <summary>Consulta de <c>GET /api/seguimiento/becas/{becaId}/estado-para-pagos</c> (design.md §6).</summary>
public sealed record ObtenerEstadoDeBecaParaPagos(Guid BecaId) : IConsulta<EstadoDeBecaParaPagosDto>;

public sealed class ObtenerEstadoDeBecaParaPagosValidator : AbstractValidator<ObtenerEstadoDeBecaParaPagos>
{
    public ObtenerEstadoDeBecaParaPagosValidator() =>
        RuleFor(x => x.BecaId).NotEmpty().WithMessage("El becaId es obligatorio.");
}

public sealed class ObtenerEstadoDeBecaParaPagosHandler(IBecasQueries consultas)
    : IRequestHandler<ObtenerEstadoDeBecaParaPagos, Result<EstadoDeBecaParaPagosDto>>
{
    public async Task<Result<EstadoDeBecaParaPagosDto>> Handle(
        ObtenerEstadoDeBecaParaPagos request,
        CancellationToken cancellationToken)
    {
        if (request.BecaId == Guid.Empty)
            return Error.Validacion("El becaId es obligatorio.");

        var dto = await consultas.ObtenerEstadoParaPagosAsync(new BecaId(request.BecaId), cancellationToken);
        return dto is not null
            ? Result.Exito(dto)
            : Error.NoEncontrado($"No existe una beca con identificador '{request.BecaId}'.");
    }
}

/// <summary>Consulta de <c>GET /api/seguimiento/becas/{becaId}</c> (design.md §6).</summary>
public sealed record ObtenerDetalleDeBeca(Guid BecaId) : IConsulta<DetalleDeBecaDto>;

public sealed class ObtenerDetalleDeBecaValidator : AbstractValidator<ObtenerDetalleDeBeca>
{
    public ObtenerDetalleDeBecaValidator() =>
        RuleFor(x => x.BecaId).NotEmpty().WithMessage("El becaId es obligatorio.");
}

public sealed class ObtenerDetalleDeBecaHandler(IBecasQueries consultas)
    : IRequestHandler<ObtenerDetalleDeBeca, Result<DetalleDeBecaDto>>
{
    public async Task<Result<DetalleDeBecaDto>> Handle(
        ObtenerDetalleDeBeca request,
        CancellationToken cancellationToken)
    {
        if (request.BecaId == Guid.Empty)
            return Error.Validacion("El becaId es obligatorio.");

        var dto = await consultas.ObtenerDetalleAsync(new BecaId(request.BecaId), cancellationToken);
        return dto is not null
            ? Result.Exito(dto)
            : Error.NoEncontrado($"No existe una beca con identificador '{request.BecaId}'.");
    }
}
