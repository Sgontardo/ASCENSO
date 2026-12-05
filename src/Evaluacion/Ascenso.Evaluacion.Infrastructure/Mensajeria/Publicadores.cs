using System.Net.Http.Json;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ascenso.Evaluacion.Infrastructure.Mensajeria;

/// <summary>
/// Entrega un mensaje de integración a los otros servicios (Comunicaciones y Auditoría del Área 6).
/// El transporte (HTTP o bus) aún no está acordado: este puerto lo aísla (D-A2-09).
/// </summary>
public interface IPublicadorDeIntegracion
{
    Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default);
}

/// <summary>
/// Publicador HTTP: envía el sobre común del Área 2 con POST a cada destino de <c>EVENTOS_DESTINOS</c>
/// (o al respaldo <c>EVALUACION_EVENTOS_DESTINO_URL</c>). Si un destino falla, el despacho falla para que el
/// mensaje del outbox quede pendiente y se reintente (criterio 6 del plan de microservicios).
/// </summary>
internal sealed class PublicadorDeIntegracionHttp : IPublicadorDeIntegracion
{
    /// <summary>Clave de configuración transversal con las URLs de los receptores, separadas por coma o punto y coma.</summary>
    public const string ClaveDestinos = "EVENTOS_DESTINOS";

    private readonly HttpClient _http;
    private readonly IReadOnlyList<Uri> _destinos;

    public PublicadorDeIntegracionHttp(HttpClient http, IEnumerable<Uri> destinos)
    {
        _http = http;
        _destinos = destinos.ToArray();
    }

    internal IReadOnlyList<Uri> Destinos => _destinos;

    /// <summary>
    /// Destinos configurados en <c>EVENTOS_DESTINOS</c>; si está vacío, el respaldo retrocompatible
    /// <c>EVALUACION_EVENTOS_DESTINO_URL</c>. Sin ninguno, la lista queda vacía y se usa el publicador en log.
    /// </summary>
    public static IReadOnlyList<Uri> DestinosDesde(IConfiguration configuracion)
    {
        var destinos = Dividir(configuracion[ClaveDestinos]);
        if (destinos.Count == 0)
            destinos = Dividir(configuracion[DependencyInjection.ClaveDestinoDeEventos]);
        return destinos;
    }

    private static List<Uri> Dividir(string? valor) =>
        (valor ?? string.Empty)
            .Split(new[] { ',', ';' }, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(destino => new Uri(destino, UriKind.Absolute))
            .ToList();

    public async Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default)
    {
        var sobre = new
        {
            eventoId = mensaje.Id,
            tipo = mensaje.Tipo,
            origen = "Ascenso.Evaluacion",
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
        _logger.LogInformation("[{Correlacion}] Evento de integración {Tipo} ({EventoId}) listo para el Área 6",
            mensaje.Correlacion, mensaje.Tipo, mensaje.Id);
        return Task.CompletedTask;
    }
}
