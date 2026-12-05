using System.Net;
using System.Net.Http.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Eventos;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Desembolsos.Infrastructure.Seguimiento;

/// <summary>
/// Respaldo HTTP hacia Seguimiento (Área 5) cuando la réplica aún no tiene la beca.
/// CONTRATO PROVISIONAL (ver design.md): GET api/seguimiento/becas/{becaId}. Solo esta clase lo conoce.
/// </summary>
public sealed class BecaOtorgadaPortAdapter : IBecaOtorgadaPort
{
    private readonly HttpClient _http;
    private readonly string _moneda;
    private readonly IReloj _reloj;

    public BecaOtorgadaPortAdapter(HttpClient http, IConfiguration configuracion, IReloj reloj)
    {
        _http = http;
        _reloj = reloj;
        _moneda = string.IsNullOrWhiteSpace(configuracion[BecaEventosAdapter.ClaveMoneda])
            ? "USD"
            : configuracion[BecaEventosAdapter.ClaveMoneda]!;
    }

    public async Task<BecaParaPagos?> ObtenerAsync(BecaId becaId, CancellationToken ct)
    {
        using var respuesta = await _http.GetAsync($"api/seguimiento/becas/{becaId.Valor}", ct);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
            return null;
        respuesta.EnsureSuccessStatusCode();

        var c = await respuesta.Content.ReadFromJsonAsync<RespuestaDeBeca>(ct);
        if (c is null || c.BecarioId is not { } becario || becario == Guid.Empty
            || c.ProgramaId is not { } programa || programa == Guid.Empty
            || c.MontoAprobadoDelPeriodo is null || c.VersionDeEstado is null)
            throw new InvalidOperationException("Seguimiento devolvió una beca incompleta.");

        // Solo por nombre: se rechazan numéricos y estados que este servicio no conoce.
        var nombre = Enum.GetNames<EstadoDeLaBeca>().FirstOrDefault(
            n => string.Equals(n, c.Estado?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (nombre is null)
            throw new InvalidOperationException("Seguimiento devolvió un estado de beca desconocido.");

        var periodo = PeriodoAcademico.Crear(c.Periodo);
        var monto = Dinero.Crear(c.MontoAprobadoDelPeriodo.Value, _moneda);
        if (periodo.EsFallo || monto.EsFallo)
            throw new InvalidOperationException("Seguimiento devolvió un periodo o un monto inválido.");

        return new BecaParaPagos(
            becaId, new BecarioId(becario), programa,
            c.UniversidadId is { } u && u != Guid.Empty ? new UniversidadId(u) : null,
            Enum.Parse<EstadoDeLaBeca>(nombre), monto.Valor, periodo.Valor,
            c.CompromisoExigido ?? false, c.CompromisoAprobado ?? false,
            c.VersionDeEstado.Value, _reloj.Ahora);
    }

    private sealed record RespuestaDeBeca(
        Guid? BecarioId, Guid? ProgramaId, Guid? UniversidadId, string? Estado, string? Periodo,
        decimal? MontoAprobadoDelPeriodo, bool? CompromisoExigido, bool? CompromisoAprobado, long? VersionDeEstado);
}

/// <summary>Solo Development: no hay fuente de respaldo, así que ninguna beca "existe" fuera de la réplica.</summary>
public sealed class BecaOtorgadaPortSimulado : IBecaOtorgadaPort
{
    public Task<BecaParaPagos?> ObtenerAsync(BecaId becaId, CancellationToken ct) =>
        Task.FromResult<BecaParaPagos?>(null);
}
