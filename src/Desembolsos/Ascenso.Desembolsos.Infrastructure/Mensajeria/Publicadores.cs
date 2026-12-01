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
    private readonly HttpClient _http;

    public PublicadorDeIntegracionHttp(HttpClient http) => _http = http;

    public async Task Publicar(OutboxFila mensaje, CancellationToken ct = default)
    {
        using var contenido = JsonDocument.Parse(mensaje.PayloadJson);
        var respuesta = await _http.PostAsJsonAsync(string.Empty, new
        {
            eventoId = mensaje.Id,
            tipo = mensaje.TipoEvento,
            origen = "Ascenso.Desembolsos",
            ocurridoEn = mensaje.CreadoEn,
            contenido = contenido.RootElement
        }, ct);
        respuesta.EnsureSuccessStatusCode();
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
