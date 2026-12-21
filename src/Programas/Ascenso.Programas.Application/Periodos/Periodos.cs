using System.Text.RegularExpressions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Periodos;

public static partial class PeriodoErrors
{
    public static readonly Error FormatoInvalido = new("Periodo.FormatoInvalido",
        "El código del periodo debe tener el formato AAAA-N (por ejemplo 2026-1).");

    public static readonly Error NoEncontrado = new("Periodo.NoEncontrado",
        "El periodo académico indicado no existe en el calendario.");

    public static readonly Error NoDisponible = new("Periodo.NoDisponible",
        "No se pudo consultar el calendario académico o el uso del periodo.");

    [GeneratedRegex(@"^\d{4}-[1-9]\d*$")]
    public static partial Regex FormatoRegex();
}

/// <summary>Resuelve el identificador del periodo académico de Calendario a partir de su código AAAA-N.</summary>
public interface IResolutorDePeriodoPorCodigo
{
    /// <summary>Devuelve el id del periodo, o null si Calendario respondió 404 (código inexistente).</summary>
    Task<Guid?> ResolverAsync(string codigo, CancellationToken ct = default);
}

/// <summary>Consulta de solo lectura: motivo por el que el periodo está ligado en Programas, o null si no lo está.</summary>
public interface IConsultaUsoDePeriodoProgramas
{
    Task<string?> MotivoDeUsoAsync(Guid periodoAcademicoId, CancellationToken ct = default);
}

public sealed record UsoDePeriodoDto(string Codigo, bool EnUso, string? Motivo);

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion, TiposDeUsuario.ServicioInterno)]
public sealed record ConsultarUsoDePeriodoQuery(string Codigo) : IRequest<Result<UsoDePeriodoDto>>;

public sealed class ConsultarUsoDePeriodoHandler(IResolutorDePeriodoPorCodigo resolutor, IConsultaUsoDePeriodoProgramas consulta)
    : IRequestHandler<ConsultarUsoDePeriodoQuery, Result<UsoDePeriodoDto>>
{
    public async Task<Result<UsoDePeriodoDto>> Handle(ConsultarUsoDePeriodoQuery query, CancellationToken ct)
    {
        var codigo = query.Codigo;
        if (string.IsNullOrWhiteSpace(codigo) || !PeriodoErrors.FormatoRegex().IsMatch(codigo))
            return Result.Failure<UsoDePeriodoDto>(PeriodoErrors.FormatoInvalido);

        try
        {
            var periodoId = await resolutor.ResolverAsync(codigo, ct);
            if (periodoId is null)
                return Result.Success(new UsoDePeriodoDto(codigo, false, null));

            var motivo = await consulta.MotivoDeUsoAsync(periodoId.Value, ct);
            return Result.Success(new UsoDePeriodoDto(codigo, motivo is not null, motivo));
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return Result.Failure<UsoDePeriodoDto>(PeriodoErrors.NoDisponible);
        }
    }
}
