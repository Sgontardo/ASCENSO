using System.Net.Http.Json;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ascenso.Comunicaciones.Infrastructure.Mensajeria;

/// <summary>Entrega un mensaje de integración a los otros servicios. El transporte queda aislado tras este puerto.</summary>
public interface IPublicadorDeIntegracion
{
    Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default);
}

/// <summary>
/// Publicador HTTP: envía el sobre común del Área 2 (<c>{ eventoId, tipo, origen, ocurridoEn, correlacion,
/// contenido }</c>) con POST a cada destino de <c>EVENTOS_DESTINOS</c>. Si un destino falla, el despacho falla
/// para que el mensaje del outbox quede pendiente y se reintente.
/// </summary>
internal sealed class PublicadorDeIntegracionHttp : IPublicadorDeIntegracion
{
    /// <summary>Clave transversal con las URLs de los receptores, separadas por coma o punto y coma.</summary>
    public const string ClaveDestinos = "EVENTOS_DESTINOS";

    public const string Origen = "Ascenso.Comunicaciones";

    private readonly HttpClient _http;
    private readonly IReadOnlyList<Uri> _destinos;

    public PublicadorDeIntegracionHttp(HttpClient http, IEnumerable<Uri> destinos)
    {
        _http = http;
        _destinos = destinos.ToArray();
    }

    public static IReadOnlyList<Uri> DestinosDesde(IConfiguration configuracion) =>
        (configuracion[ClaveDestinos] ?? string.Empty)
            .Split(new[] { ',', ';' }, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(destino => new Uri(destino, UriKind.Absolute))
            .ToList();

    public async Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default)
    {
        var sobre = new
        {
            eventoId = mensaje.Id,
            tipo = mensaje.Tipo,
            origen = Origen,
            ocurridoEn = mensaje.OcurridoEn,
            correlacion = mensaje.Correlacion,
            contenido = System.Text.Json.JsonDocument.Parse(mensaje.Contenido).RootElement
        };

        foreach (var destino in _destinos)
        {
            var respuesta = await _http.PostAsJsonAsync(destino, sobre, ct);
            respuesta.EnsureSuccessStatusCode();
        }
    }
}

/// <summary>Publicador de desarrollo: sin destino configurado, solo deja constancia en el log.</summary>
internal sealed class PublicadorDeIntegracionEnLog : IPublicadorDeIntegracion
{
    private readonly ILogger<PublicadorDeIntegracionEnLog> _logger;

    public PublicadorDeIntegracionEnLog(ILogger<PublicadorDeIntegracionEnLog> logger) => _logger = logger;

    public Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default)
    {
        _logger.LogInformation("[{Correlacion}] Evento de integración {Tipo} ({EventoId}) listo para publicar",
            mensaje.Correlacion, mensaje.Tipo, mensaje.Id);
        return Task.CompletedTask;
    }
}
