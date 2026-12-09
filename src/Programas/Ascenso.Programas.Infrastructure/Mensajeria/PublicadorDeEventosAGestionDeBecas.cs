using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Domain.Ofertas.Events;
using Ascenso.Programas.Infrastructure.Adapters;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

internal sealed class PublicadorDeEventosAGestionDeBecas(IPublicadorDeIntegracion otrosDestinos,
    IHttpClientFactory clientes, IConfiguration configuracion, Uri destino) : IPublicadorDeIntegracion
{
    internal const string Cliente = "EventosAGestionDeBecas";
    internal const string ClaveDestino = "PROGRAMAS_GESTION_BECAS_EVENTOS_URL";
    private static readonly string[] TiposDeOtorgamiento = [nameof(OfertaAceptada), nameof(CompromisoAprobado)];

    public IReadOnlyCollection<string>? TiposConDestino => otrosDestinos.TiposConDestino is { } tipos
        ? tipos.Union(TiposDeOtorgamiento).ToArray()
        : null;

    public async Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default)
    {
        if (TiposDeOtorgamiento.Contains(mensaje.Tipo))
        {
            using var http = clientes.CreateClient(Cliente);
            using var contenido = JsonDocument.Parse(mensaje.Contenido);
            using var solicitud = new HttpRequestMessage(HttpMethod.Post, destino)
            {
                Content = JsonContent.Create(PublicadorDeIntegracionHttp.CrearSobre(mensaje, contenido.RootElement))
            };
            solicitud.Headers.Authorization = await CredencialesDeServicio.ObtenerAsync(http, configuracion, "PROGRAMAS_GESTION_BECAS", ct);
            using var respuesta = await http.SendAsync(solicitud, ct);
            respuesta.EnsureSuccessStatusCode();
        }

        if (otrosDestinos.TiposConDestino?.Contains(mensaje.Tipo) != false)
            await otrosDestinos.Publicar(mensaje, ct);
    }
}
