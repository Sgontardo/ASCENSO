using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure.Calendario;
using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.GestionDeBecas.Infrastructure.Seguimiento;

internal sealed class IntervaloAcademicoHttp(IHttpClientFactory clientes, IConfiguration config) : IIntervaloAcademico
{
    public async Task<IntervaloAcademico?> Obtener(Guid periodo, CancellationToken ct)
    {
        var url = config[ConsultaDePeriodosHttp.ClaveUrl]?.TrimEnd('/');
        if (!Uri.TryCreate(url, UriKind.Absolute, out _)) return null;
        if (!url!.EndsWith("/api/calendario", StringComparison.OrdinalIgnoreCase)) url += "/api/calendario";
        try
        {
            using var cliente = clientes.CreateClient(ConsultaDePeriodosHttp.NombreHttpClient);
            var dto = await cliente.GetFromJsonAsync<Fechas>($"{url}/periodos/{periodo}", ct);
            return dto?.Id == periodo ? new(dto.FechaInicio, dto.FechaFin) : null;
        }
        catch (Exception e) when (!ct.IsCancellationRequested && e is HttpRequestException or TaskCanceledException or JsonException)
        {
            return null;
        }
    }

    sealed record Fechas(Guid Id, DateOnly FechaInicio, DateOnly FechaFin);
}

public sealed class ProcesoDeAlertasDeReporte(IServiceScopeFactory scopes, IBecasQueries consultas,
    IReloj reloj, TimeZoneInfo zona, OpcionesDeAlertas opciones, ILogger<ProcesoDeAlertasDeReporte> log)
{
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    [AutomaticRetry(Attempts = 0)]
    public async Task Ejecutar(CancellationToken ct)
    {
        var dia = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.Ahora, zona).DateTime);
        var cursor = Guid.Empty;
        var fallos = 0;
        while (true)
        {
            var lote = await consultas.Vencidas(dia, cursor, opciones.Lote, ct);
            if (lote.Length == 0) break;
            foreach (var candidato in lote)
            {
                ct.ThrowIfCancellationRequested();
                await using var scope = scopes.CreateAsyncScope();
                try
                {
                    await scope.ServiceProvider.GetRequiredService<AlertarReportesNoEntregados>().Procesar(candidato, ct);
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    log.LogError(ex, "No se pudo procesar el seguimiento {SeguimientoId}", candidato.Id);
                    fallos++;
                }
            }
            cursor = lote[^1].Id;
        }
        await using var resumen = scopes.CreateAsyncScope();
        await resumen.ServiceProvider.GetRequiredService<IAlertasDeReporte>().Resumir(reloj.Ahora.ToUniversalTime(), ct);
        if (fallos > 0) throw new InvalidOperationException($"Quedan {fallos} seguimientos por reintentar.");
    }
}
