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
    private readonly IEntregasDeOutbox? _entregas;

    public PublicadorDeIntegracionHttp(HttpClient http) : this(http, Array.Empty<Uri>(), null) { }

    public PublicadorDeIntegracionHttp(HttpClient http, IReadOnlyList<Uri> destinos, IEntregasDeOutbox? entregas = null)
    {
        _http = http;
        _destinos = destinos;
        _entregas = entregas;
    }

    public static IReadOnlyList<Uri> DestinosDesde(string? valorPrimario, string? valorRespaldo = null)
    {
        var destinos = Dividir(valorPrimario);
        return destinos.Count > 0 ? destinos : Dividir(valorRespaldo);
    }

    private static List<Uri> Dividir(string? valor) =>
        (valor ?? string.Empty)
            .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ValidarDestino)
            .Distinct()
            .ToList();

    private static Uri ValidarDestino(string texto)
    {
        if (!Uri.TryCreate(texto, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || !string.IsNullOrEmpty(uri.UserInfo))
            throw new InvalidOperationException($"Destino de eventos inválido: '{texto}'. Debe ser http(s) sin credenciales.");
        return uri;
    }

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
            using var respuesta = await _http.PostAsJsonAsync(string.Empty, sobre, ct);
            respuesta.EnsureSuccessStatusCode();
            return;
        }

        List<Exception>? fallos = null;
        foreach (var destino in _destinos)
        {
            var claveDestino = destino.AbsoluteUri;
            if (_entregas is not null && await _entregas.YaCompletadoAsync(mensaje.Id, claveDestino, ct))
                continue;

            try
            {
                using var respuesta = await _http.PostAsJsonAsync(destino, sobre, ct);
                respuesta.EnsureSuccessStatusCode();
                if (_entregas is not null)
                    await _entregas.RegistrarEntregaAsync(mensaje.Id, claveDestino, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                if (_entregas is not null)
                    await _entregas.RegistrarFallaAsync(mensaje.Id, claveDestino, ex.Message, ct);
                fallos ??= new List<Exception>();
                fallos.Add(ex);
            }
        }

        if (fallos is { Count: > 0 })
            throw fallos.Count == 1 ? fallos[0] : new AggregateException("Falló el envío a uno o más destinos.", fallos);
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
