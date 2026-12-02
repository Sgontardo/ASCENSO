using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Domain.Ofertas.Events;
using Ascenso.Programas.Infrastructure.Adapters;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

internal sealed class PublicadorDeResultadosDePostulacion(IPublicadorDeIntegracion otrosDestinos,
    IHttpClientFactory clientes, IConfiguration configuracion, Uri destino) : IPublicadorDeIntegracion
{
    internal const string Cliente = "ResultadosDePostulacion";
    private static readonly string[] TiposDeResultados = [nameof(OfertaEmitida), nameof(PostulacionRechazadaPorDobleBeneficio)];

    public IReadOnlyCollection<string>? TiposConDestino => otrosDestinos.TiposConDestino is { } tipos
        ? tipos.Union(TiposDeResultados).ToArray()
        : null;

    public async Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default)
    {
        if (TiposDeResultados.Contains(mensaje.Tipo))
        {
            using var http = clientes.CreateClient(Cliente);
            using var json = JsonDocument.Parse(mensaje.Contenido);
            var datos = json.RootElement;
            Guid? ofertaId = mensaje.Tipo == nameof(OfertaEmitida) ? datos.GetProperty("ofertaId").GetGuid() : null;
            using var solicitud = new HttpRequestMessage(HttpMethod.Post, destino)
            {
                Content = JsonContent.Create(new
                {
                    eventoId = mensaje.Id, tipo = mensaje.Tipo, mensaje.OcurridoEn,
                    contenido = new
                    {
                        postulacionId = datos.GetProperty("postulacionId").GetGuid(), programaId = datos.GetProperty("programaId").GetGuid(),
                        cicloId = datos.GetProperty("cicloId").GetGuid(), postulanteId = datos.GetProperty("postulanteId").GetGuid(), ofertaId
                    }
                })
            };
            solicitud.Headers.Authorization = await CredencialesParaPostulaciones.ObtenerAsync(http, configuracion, ct);
            using var respuesta = await http.SendAsync(solicitud, ct);
            respuesta.EnsureSuccessStatusCode();
        }
        if (otrosDestinos.TiposConDestino?.Contains(mensaje.Tipo) != false)
            await otrosDestinos.Publicar(mensaje, ct);
    }
}
