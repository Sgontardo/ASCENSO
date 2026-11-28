using System.Net.Http.Json;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Microsoft.Extensions.Logging;

namespace Ascenso.Postulaciones.Infrastructure.Mensajeria;

/// <summary>
/// Entrega un mensaje de integración a los otros servicios. El transporte (HTTP o bus) aún no está
/// acordado: este puerto lo aísla (D-A1-05).
/// </summary>
public interface IPublicadorDeIntegracion
{
    Task Publicar(OutboxRegistro mensaje, CancellationToken cancellationToken = default);
}

/// <summary>Publicador HTTP: envía cada mensaje con POST al destino configurado.</summary>
internal sealed class PublicadorDeIntegracionHttp(HttpClient http) : IPublicadorDeIntegracion
{
    public async Task Publicar(OutboxRegistro mensaje, CancellationToken cancellationToken = default)
    {
        var respuesta = await http.PostAsJsonAsync(string.Empty, new
        {
            eventoId = mensaje.EventoId,
            nombre = mensaje.Nombre,
            version = mensaje.Version,
            origen = "Ascenso.Postulaciones",
            ocurridoEn = mensaje.OcurridoEn,
            actor = mensaje.Actor,
            programaId = mensaje.ProgramaId,
            personaId = mensaje.PersonaId,
            datos = System.Text.Json.JsonDocument.Parse(mensaje.DatosJson).RootElement
        }, cancellationToken);

        respuesta.EnsureSuccessStatusCode();
    }
}

/// <summary>Publicador de desarrollo: sin destino configurado, solo deja constancia en el log.</summary>
internal sealed class PublicadorDeIntegracionEnLog(ILogger<PublicadorDeIntegracionEnLog> logger) : IPublicadorDeIntegracion
{
    public Task Publicar(OutboxRegistro mensaje, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Evento de integración {Nombre} ({EventoId}) listo para publicar; no hay destino configurado",
            mensaje.Nombre, mensaje.EventoId);
        return Task.CompletedTask;
    }
}
