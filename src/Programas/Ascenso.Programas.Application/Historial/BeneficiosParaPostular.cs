using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Historial;

public sealed record BeneficioParaPostularDto(
    Guid BecaId, Guid ProgramaId, string NombrePrograma, Guid PeriodoAcademicoId, bool EsCompleta, string Estado);

public sealed record ConfiguracionParaPostularDto(Guid Id, string Nombre, bool EsCompleta, bool PermiteAcumulacion, string Estado);

public interface IBeneficiosParaPostular
{
    Task<IReadOnlyList<BeneficioParaPostularDto>> ConsultarAsync(string identificacion, CancellationToken ct);
}

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record ConsultarBeneficiosParaPostular(string Identificacion)
    : IRequest<Result<IReadOnlyList<BeneficioParaPostularDto>>>;

public sealed class ConsultarBeneficiosParaPostularHandler(IBeneficiosParaPostular beneficios)
    : IRequestHandler<ConsultarBeneficiosParaPostular, Result<IReadOnlyList<BeneficioParaPostularDto>>>
{
    public async Task<Result<IReadOnlyList<BeneficioParaPostularDto>>> Handle(
        ConsultarBeneficiosParaPostular consulta, CancellationToken ct)
    {
        var identificacion = consulta.Identificacion?.Trim().ToUpperInvariant();
        if (identificacion is null || identificacion.Length is < 2 or > 33
            || identificacion[0] is not ('V' or 'E' or 'P')
            || identificacion[1..].Any(c => char.IsWhiteSpace(c) || c is '.' or '-'))
        {
            return Result.Failure<IReadOnlyList<BeneficioParaPostularDto>>(new Error(
                "DobleBeneficio.IdentificacionInvalida", "Indique una identificación normalizada."));
        }

        return Result.Success(await beneficios.ConsultarAsync(identificacion, ct));
    }
}

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record ConsultarConfiguracionParaPostular(Guid ProgramaId)
    : IRequest<Result<ConfiguracionParaPostularDto>>;

public sealed class ConsultarConfiguracionParaPostularHandler(IProgramaDeBecaRepository programas)
    : IRequestHandler<ConsultarConfiguracionParaPostular, Result<ConfiguracionParaPostularDto>>
{
    public async Task<Result<ConfiguracionParaPostularDto>> Handle(
        ConsultarConfiguracionParaPostular consulta, CancellationToken ct)
    {
        var programa = await programas.ObtenerPorIdAsync(consulta.ProgramaId, ct);
        if (programa is null)
            return Result.Failure<ConfiguracionParaPostularDto>(ProgramaErrors.NoEncontrado);

        return Result.Success(new ConfiguracionParaPostularDto(programa.Id, programa.Nombre.Valor,
            programa.Cobertura.Tipo == TipoCobertura.Total, programa.PermiteAcumulacion, programa.Estado.ToString()));
    }
}
