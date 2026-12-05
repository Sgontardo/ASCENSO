using System.Net;
using System.Net.Http.Json;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

internal sealed class ManejadorHttpFalso : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

    public ManejadorHttpFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;

    public List<string> Rutas { get; } = new();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct)
    {
        Rutas.Add(solicitud.RequestUri!.PathAndQuery);
        return Task.FromResult(_responder(solicitud));
    }

    public static HttpResponseMessage Json(HttpStatusCode codigo, object cuerpo) =>
        new(codigo) { Content = JsonContent.Create(cuerpo) };

    public static HttpResponseMessage Vacia(HttpStatusCode codigo) => new(codigo);
}
