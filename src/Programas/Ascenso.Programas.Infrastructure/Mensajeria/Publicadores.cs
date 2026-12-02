using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Infrastructure.Persistence.Entities;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

/// <summary>Entrega un mensaje de integración a los otros servicios (design decisión 6).</summary>
public interface IPublicadorDeIntegracion
{
    // null indica que todos los tipos tienen destino; una lista vacía indica que ninguno lo tiene.
    IReadOnlyCollection<string>? TiposConDestino { get; }
    Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default);
}

/// <summary>
/// Publicador HTTP: envía cada mensaje con <c>POST</c> y el sobre del Área 2 a cada URL de <c>EVENTOS_DESTINOS</c>.
/// Si un destino falla, lanza: el mensaje queda pendiente y se reintenta entero en la siguiente corrida (los
/// receptores descartan los duplicados por <c>eventoId</c>).
/// </summary>
public sealed class PublicadorDeIntegracionHttp : IPublicadorDeIntegracion
{
    public const string Origen = "Ascenso.Programas";
    public const string ClaveDestinos = "EVENTOS_DESTINOS";

    private readonly HttpClient _http;
    private readonly IReadOnlyList<Uri> _destinos;

    public PublicadorDeIntegracionHttp(HttpClient http, IReadOnlyList<Uri> destinos)
    {
        _http = http;
        _destinos = destinos;
    }

    public IReadOnlyCollection<string>? TiposConDestino => _destinos.Count == 0 ? Array.Empty<string>() : null;

    /// <summary>Lee la lista de destinos de <c>EVENTOS_DESTINOS</c> (URLs separadas por coma o punto y coma).</summary>
    public static IReadOnlyList<Uri> DestinosDesde(string? valor)
        => (valor ?? string.Empty)
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(u => new Uri(u, UriKind.Absolute))
            .ToList();

    public async Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default)
    {
        using var contenido = JsonDocument.Parse(mensaje.Contenido);
        var sobre = new
        {
            eventoId = mensaje.Id,
            tipo = mensaje.Tipo,
            origen = Origen,
            ocurridoEn = mensaje.OcurridoEn,
            correlacion = mensaje.Correlacion,
            contenido = contenido.RootElement
        };

        foreach (var destino in _destinos)
        {
            using var respuesta = await _http.PostAsJsonAsync(destino, sobre, ct);
            if (!respuesta.IsSuccessStatusCode)
                throw new HttpRequestException(
                    $"{destino} respondió HTTP {(int)respuesta.StatusCode} al evento {mensaje.Tipo} ({mensaje.Id}).");
        }
    }
}
