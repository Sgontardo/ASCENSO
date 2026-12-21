using System.Text.RegularExpressions;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using MediatR;

namespace Ascenso.Postulaciones.Application.Ciclos;

public sealed record UsoDePeriodoDto(string Codigo, bool EnUso, string? Motivo);

public sealed record ConsultarUsoDePeriodoQuery(string Codigo) : IConsulta<UsoDePeriodoDto>;

public interface IConsultaUsoDePeriodo
{
    Task<bool> EstaEnUsoAsync(string codigo, CancellationToken ct = default);
}

public sealed partial class ConsultarUsoDePeriodoQueryHandler(IConsultaUsoDePeriodo consultaUso)
    : IRequestHandler<ConsultarUsoDePeriodoQuery, Result<UsoDePeriodoDto>>
{
    public static readonly Error FormatoInvalido = Error.Validacion(
        "Periodo.FormatoInvalido", "El código del periodo debe tener el formato AAAA-N (por ejemplo 2026-1).");

    public static readonly Error NoDisponible = Error.ServicioNoDisponible(
        "Periodo.NoDisponible", "No se pudo consultar el uso del periodo académico.");

    public async Task<Result<UsoDePeriodoDto>> Handle(ConsultarUsoDePeriodoQuery consulta, CancellationToken ct)
    {
        var codigo = consulta.Codigo;
        if (string.IsNullOrWhiteSpace(codigo) || !FormatoRegex().IsMatch(codigo))
            return FormatoInvalido;

        try
        {
            var enUso = await consultaUso.EstaEnUsoAsync(codigo, ct);
            return new UsoDePeriodoDto(
                codigo,
                enUso,
                enUso ? "El periodo tiene ciclos de postulación ligados." : null);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return NoDisponible;
        }
    }

    [GeneratedRegex(@"^\d{4}-[12]$")]
    private static partial Regex FormatoRegex();
}
