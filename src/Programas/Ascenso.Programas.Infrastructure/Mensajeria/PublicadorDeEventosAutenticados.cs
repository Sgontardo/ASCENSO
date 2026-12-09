using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Infrastructure.Adapters;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

internal sealed class PublicadorDeEventosAutenticados(IPublicadorDeIntegracion otrosDestinos,
    IHttpClientFactory clientes, IConfiguration configuracion, Uri destino, string prefijoCredenciales,
    IReadOnlyCollection<string> tiposAutenticados) : IPublicadorDeIntegracion
{
    internal const string Cliente = "EventosAutenticados";

    internal static Uri? DestinoDesde(IConfiguration configuracion, string prefijo)
    {
        var clave = $"{prefijo}_EVENTOS_URL";
        var url = configuracion[clave];
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var destino)
            || destino.Scheme is not ("http" or "https") || destino.UserInfo.Length != 0)
            throw new InvalidOperationException($"{clave} debe ser una URL HTTP o HTTPS sin credenciales.");
        return destino;
    }

    public IReadOnlyCollection<string>? TiposConDestino => otrosDestinos.TiposConDestino is { } tipos
        ? tipos.Union(tiposAutenticados).ToArray()
        : null;

    public async Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default)
    {
        if (tiposAutenticados.Contains(mensaje.Tipo))
        {
            using var http = clientes.CreateClient(Cliente);
            using var contenido = JsonDocument.Parse(mensaje.Contenido);
            using var solicitud = new HttpRequestMessage(HttpMethod.Post, destino)
            {
                Content = JsonContent.Create(PublicadorDeIntegracionHttp.CrearSobre(mensaje, contenido.RootElement))
            };
            solicitud.Headers.Authorization = await CredencialesDeServicio.ObtenerAsync(http, configuracion, prefijoCredenciales, ct);
            using var respuesta = await http.SendAsync(solicitud, ct);
            respuesta.EnsureSuccessStatusCode();
        }

        if (otrosDestinos.TiposConDestino?.Contains(mensaje.Tipo) != false)
            await otrosDestinos.Publicar(mensaje, ct);
    }
}
