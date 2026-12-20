using System.Net;
using System.Net.Http.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Integracion;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Infrastructure.Calendario;

/// <summary>
/// Calendario Académico (Área 7). CONTRATO PROVISIONAL (ver design.md):
/// GET api/calendario/periodo-actual y GET api/calendario/periodos/por-codigo/{codigo}, ambos
/// { codigo, fechaInicio, fechaFin }. Solo esta clase lo conoce.
/// </summary>
public sealed class ConsultaDePeriodoAdapter : IConsultaDePeriodo
{
    private readonly HttpClient _http;

    public ConsultaDePeriodoAdapter(HttpClient http) => _http = http;

    public Task<PeriodoDelCalendario?> ObtenerAsync(PeriodoAcademico codigo, CancellationToken ct) =>
        Leer($"api/calendario/periodos/por-codigo/{Uri.EscapeDataString(codigo.Codigo)}", ct);

    public Task<PeriodoDelCalendario?> ObtenerActualAsync(CancellationToken ct) =>
        Leer("api/calendario/periodo-actual", ct);

    private async Task<PeriodoDelCalendario?> Leer(string ruta, CancellationToken ct)
    {
        using var respuesta = await _http.GetAsync(ruta, ct);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
            return null;
        respuesta.EnsureSuccessStatusCode();

        var c = await respuesta.Content.ReadFromJsonAsync<RespuestaDePeriodo>(ct);
        if (c is null || c.FechaInicio is null || c.FechaFin is null)
            throw new InvalidOperationException("Calendario Académico no informó las fechas del periodo.");

        var codigo = PeriodoAcademico.Crear(c.Codigo);
        if (codigo.EsFallo)
            throw new InvalidOperationException("Calendario Académico devolvió un código de periodo inválido.");
        var periodo = PeriodoDelCalendario.Crear(codigo.Valor, c.FechaInicio.Value, c.FechaFin.Value);
        if (periodo.EsFallo)
            throw new InvalidOperationException("Calendario Académico devolvió fechas de periodo inválidas.");

        return periodo.Valor;
    }

    public async Task<bool> CoincideAsync(Guid id, PeriodoAcademico codigo, DateOnly fecha, CancellationToken ct)
    {
        using var respuesta = await _http.GetAsync($"api/calendario/periodos/{id}", ct);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
            return false;
        respuesta.EnsureSuccessStatusCode();

        var dto = await respuesta.Content.ReadFromJsonAsync<RespuestaDePeriodo>(ct);
        if (dto?.Id != id || dto.FechaInicio is not DateOnly inicio || dto.FechaFin is not DateOnly fin ||
            fecha > fin || (fecha < inicio && !string.Equals(dto.Estado, "Actual", StringComparison.OrdinalIgnoreCase))) return false;
        var periodo = PeriodoAcademico.Crear(dto.Codigo);
        return periodo.EsExito && periodo.Valor == codigo;
    }

    private sealed record RespuestaDePeriodo(string? Codigo, DateOnly? FechaInicio, DateOnly? FechaFin, Guid? Id,
        string? Estado);
}

/// <summary>Solo Development. Periodo 1: 1-mar a 30-jun; periodo 2: 1-sep a 31-dic; otros números no existen.</summary>
public sealed class ConsultaDePeriodoSimulada : IConsultaDePeriodo
{
    // El simulador de fechas no acredita identificadores de periodos reales.
    public Task<bool> CoincideAsync(Guid id, PeriodoAcademico codigo, DateOnly fecha, CancellationToken ct)
        => Task.FromResult(false);

    public Task<PeriodoDelCalendario?> ObtenerAsync(PeriodoAcademico codigo, CancellationToken ct)
    {
        var (inicio, fin) = codigo.Numero switch
        {
            1 => (new DateOnly(codigo.Anio, 3, 1), new DateOnly(codigo.Anio, 6, 30)),
            2 => (new DateOnly(codigo.Anio, 9, 1), new DateOnly(codigo.Anio, 12, 31)),
            _ => (default, default)
        };
        if (inicio == default)
            return Task.FromResult<PeriodoDelCalendario?>(null);

        return Task.FromResult<PeriodoDelCalendario?>(PeriodoDelCalendario.Crear(codigo, inicio, fin).Valor);
    }

    public Task<PeriodoDelCalendario?> ObtenerActualAsync(CancellationToken ct) =>
        ObtenerAsync(PeriodoAcademico.Crear("2026-1").Valor, ct);
}

public static class ConsultaDePeriodoExtensions
{
    public const string ClaveUrl = "AREA7_CALENDARIO_URL";
    public const string ClaveSimulado = "AREA7_CALENDARIO_SIMULADO";

    public static IServiceCollection AgregarConsultaDePeriodo(
        this IServiceCollection services, IConfiguration configuracion, bool esDesarrollo)
    {
        var simulado = configuracion.LeerBooleano(ClaveSimulado);
        var url = configuracion[ClaveUrl];

        if (simulado && !esDesarrollo)
            throw new InvalidOperationException($"{ClaveSimulado} solo está permitido en Development.");

        if (simulado || string.IsNullOrWhiteSpace(url))
        {
            if (!simulado && !esDesarrollo)
                throw new InvalidOperationException(
                    $"Falta {ClaveUrl}: sin Calendario Académico no se conocen las fechas del periodo.");
            services.AddScoped<IConsultaDePeriodo, ConsultaDePeriodoSimulada>();
            return services;
        }

        var baseUri = UrlsDeServicios.BaseHttp(ClaveUrl, url);
        services.AddHttpClient<IConsultaDePeriodo, ConsultaDePeriodoAdapter>(http =>
        {
            http.BaseAddress = baseUri;
            http.Timeout = TimeSpan.FromSeconds(5);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        return services;
    }
}
