using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Periodos;

public sealed record UsoDePeriodoDto(string Codigo, bool EnUso, string? Motivo);

public sealed record ConsultarUsoDePeriodoQuery(string Codigo) : IConsulta<UsoDePeriodoDto>;

/// <summary>Consulta de solo lectura del uso de un periodo en las tablas de Gestión de Becas (CA-78.6).</summary>
public interface IConsultaUsoDePeriodo
{
    /// <summary>Devuelve el motivo del primer tipo ligado al código normalizado <c>AAAA-N</c>, o null si no está en uso.</summary>
    Task<string?> MotivoDeUsoAsync(string codigoNormalizado, CancellationToken ct = default);
}

public static class UsoDePeriodoErrors
{
    public static readonly Error NoDisponible =
        new("Periodo.NoDisponible", "No se pudo consultar el uso del periodo académico.");
}

public sealed class ConsultarUsoDePeriodoQueryHandler(IConsultaUsoDePeriodo consulta)
    : IRequestHandler<ConsultarUsoDePeriodoQuery, Result<UsoDePeriodoDto>>
{
    public async Task<Result<UsoDePeriodoDto>> Handle(ConsultarUsoDePeriodoQuery query, CancellationToken ct)
    {
        var periodo = PeriodoAcademico.Crear(query.Codigo);
        if (periodo.EsFallo)
            return periodo.Error;

        var codigo = $"{periodo.Valor.Anio}-{periodo.Valor.Numero}";
        try
        {
            var motivo = await consulta.MotivoDeUsoAsync(codigo, ct);
            return new UsoDePeriodoDto(codigo, motivo is not null, motivo);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return UsoDePeriodoErrors.NoDisponible;
        }
    }
}
