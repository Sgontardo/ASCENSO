using System.Net.Http.Json;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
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

/// <summary>Publicador HTTP: envía cada mensaje con POST al destino configurado (EVALUACION_EVENTOS_DESTINO_URL).</summary>
internal sealed class PublicadorDeIntegracionHttp : IPublicadorDeIntegracion
{
    private readonly HttpClient _http;

    public PublicadorDeIntegracionHttp(HttpClient http) => _http = http;

    public async Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default)
    {
        var respuesta = await _http.PostAsJsonAsync(string.Empty, new
        {
            eventoId = mensaje.Id,
            tipo = mensaje.Tipo,
            origen = "Ascenso.Evaluacion",
            ocurridoEn = mensaje.OcurridoEn,
            correlacion = mensaje.Correlacion,
            contenido = System.Text.Json.JsonDocument.Parse(mensaje.Contenido).RootElement
        }, ct);
        respuesta.EnsureSuccessStatusCode();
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
