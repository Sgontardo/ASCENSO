using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Conclusion;
using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.GestionDeBecas.Infrastructure.Mensajeria;

// D14: consulta a Desembolsos (Área 4) por becaId y periodo normalizado. Falla cerrado devolviendo null.
internal sealed class ConsultaDeDesembolsosPendientesHttp(
    HttpClient cliente,
    IConfiguration configuracion,
    IConsultaDePeriodos periodos) : IConsultaDeDesembolsosPendientes
{
    private const string Prefijo = "GESTION_BECAS_DESEMBOLSOS";
    private sealed record DesembolsoProgramado(Guid DesembolsoId, Guid BecaId);

    public async Task<bool?> HayProgramados(Guid becaId, Guid periodoId, CancellationToken ct)
    {
        if (becaId == Guid.Empty || periodoId == Guid.Empty)
            return null;

        var baseUri = ResolverBase();
        if (baseUri is null)
            return null;

        var periodo = await periodos.ObtenerPorIdAsync(periodoId, ct);
        if (periodo.EsFallo)
            return null;

        try
        {
            var ruta = $"{baseUri.ToString().TrimEnd('/')}/api/desembolsos/programados" +
                       $"?becaId={becaId}&periodo={Uri.EscapeDataString(periodo.Valor.Codigo)}";
            using var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta);
            solicitud.Headers.Authorization = await CredencialesDeServicio.ObtenerAsync(cliente, configuracion, Prefijo, ct);
            using var respuesta = await cliente.SendAsync(solicitud, ct);
            if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
            {
                CredencialesDeServicio.Invalidar(configuracion, Prefijo, solicitud.Headers.Authorization?.Parameter);
                return null;
            }
            if (!respuesta.IsSuccessStatusCode)
                return null;

            var lista = await respuesta.Content.ReadFromJsonAsync<DesembolsoProgramado[]>(ct);
            if (lista is null || lista.Any(d => d.BecaId != becaId))
                return null;

            return lista.Length > 0;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException or IOException)
        {
            return null;
        }
    }

    private Uri? ResolverBase()
    {
        var directa = configuracion["DESEMBOLSOS_URL"];
        if (Uri.TryCreate(directa, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && uri.UserInfo.Length == 0)
            return uri;

        var eventos = configuracion["GESTION_BECAS_DESEMBOLSOS_EVENTOS_URL"];
        if (Uri.TryCreate(eventos, UriKind.Absolute, out var uriEventos) && uriEventos.Scheme is "http" or "https" && uriEventos.UserInfo.Length == 0)
            return new Uri(uriEventos.GetLeftPart(UriPartial.Authority), UriKind.Absolute);

        return null;
    }
}

public sealed class ProcesoDeConclusion(IServiceScopeFactory scopes, IBecasQueries consultas, ILogger<ProcesoDeConclusion> log)
{
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    [AutomaticRetry(Attempts = 0)]
    public async Task Ejecutar(bool fin, CancellationToken ct)
    {
        Guid? despues = null;
        var fallos = 0;
        while (true)
        {
            var lote = await consultas.CandidatasAsync(fin, despues, ct);
            if (lote.Count == 0) break;
            foreach (var id in lote)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<ProcesarConclusion>().Ejecutar(id, fin, ct);
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    log.LogError(ex, "Falló el procesamiento de la beca {BecaId}", id);
                    fallos++;
                }
            }
            despues = lote[^1];
        }
        if (fallos > 0) throw new InvalidOperationException($"Quedan {fallos} becas por reintentar.");
    }
}
