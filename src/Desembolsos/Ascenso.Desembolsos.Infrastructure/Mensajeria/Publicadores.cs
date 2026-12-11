using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.Extensions.Logging;

namespace Ascenso.Desembolsos.Infrastructure.Mensajeria;

public interface IPublicadorDeIntegracion
{
    Task Publicar(OutboxFila mensaje, CancellationToken ct = default);
}

public sealed class PublicadorDeIntegracionHttp : IPublicadorDeIntegracion
{
    public const string ClaveDestinos = "EVENTOS_DESTINOS";

    private readonly HttpClient _http;
    private readonly IReadOnlyList<Uri> _destinos;

    public PublicadorDeIntegracionHttp(HttpClient http) : this(http, Array.Empty<Uri>()) { }

    public PublicadorDeIntegracionHttp(HttpClient http, IReadOnlyList<Uri> destinos)
    {
        _http = http;
        _destinos = destinos;
    }

    public static IReadOnlyList<Uri> DestinosDesde(string? valorPrimario, string? valorRespaldo = null)
    {
        var destinos = Dividir(valorPrimario);
        return destinos.Count > 0 ? destinos : Dividir(valorRespaldo);
    }

    private static List<Uri> Dividir(string? valor) =>
        (valor ?? string.Empty)
            .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(u => new Uri(u, UriKind.Absolute))
            .Distinct()
            .ToList();

    public async Task Publicar(OutboxFila mensaje, CancellationToken ct = default)
    {
        using var contenido = JsonDocument.Parse(mensaje.PayloadJson);
        var sobre = new
        {
            eventoId = mensaje.Id,
            tipo = mensaje.TipoEvento,
            origen = "Ascenso.Desembolsos",
            ocurridoEn = mensaje.CreadoEn,
            contenido = contenido.RootElement
        };

        if (_destinos.Count == 0)
        {
            var respuesta = await _http.PostAsJsonAsync(string.Empty, sobre, ct);
            respuesta.EnsureSuccessStatusCode();
            return;
        }

        foreach (var destino in _destinos)
        {
            using var respuesta = await _http.PostAsJsonAsync(destino, sobre, ct);
            respuesta.EnsureSuccessStatusCode();
        }
    }
}

/// <summary>Desarrollo: sin URL de destino, solo deja constancia en el log.</summary>
public sealed class PublicadorDeIntegracionEnLog : IPublicadorDeIntegracion
{
    private readonly ILogger<PublicadorDeIntegracionEnLog> _logger;

    public PublicadorDeIntegracionEnLog(ILogger<PublicadorDeIntegracionEnLog> logger) => _logger = logger;

    public Task Publicar(OutboxFila mensaje, CancellationToken ct = default)
    {
        _logger.LogInformation("Evento de integración {Tipo} ({EventoId}) listo para el Área 6",
            mensaje.TipoEvento, mensaje.Id);
        return Task.CompletedTask;
    }
}
