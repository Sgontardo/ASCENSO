using System.Net;
using System.Net.Http.Headers;
using Ascenso.Programas.Infrastructure.Adapters;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

/// <summary>
/// Adjunta el JWT M2M de Programas (<c>PROGRAMAS_EVENTOS_CLIENT_ID</c>/<c>_SECRET</c>) a las peticiones hacia
/// <c>POST /internos/eventos</c>, con caché corta en memoria e invalidación ante <c>401</c>. Si faltan las
/// credenciales deja pasar la solicitud sin cabecera para conservar la compatibilidad de desarrollo local.
/// </summary>
internal sealed class ManejadorTokenDeEventos : DelegatingHandler
{
    internal const string PrefijoPorDefecto = "PROGRAMAS_EVENTOS";
    internal const string NombreClienteToken = "KeycloakTokenDeEventos";

    private readonly IHttpClientFactory _clientes;
    private readonly IConfiguration _configuracion;
    private readonly string _prefijo;
    private readonly SemaphoreSlim _bloqueo = new(1, 1);
    private AuthenticationHeaderValue? _token;
    private DateTimeOffset _venceEn;

    public ManejadorTokenDeEventos(
        IHttpClientFactory clientes,
        IConfiguration configuracion,
        string prefijo = PrefijoPorDefecto)
    {
        _clientes = clientes;
        _configuracion = configuracion;
        _prefijo = prefijo;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (request.Headers.Authorization is null && !TieneCredenciales(out _, out _))
            return await base.SendAsync(request, ct);

        AuthenticationHeaderValue? usado = null;
        if (request.Headers.Authorization is null)
        {
            usado = await ObtenerTokenAsync(ct);
            request.Headers.Authorization = usado;
        }

        var respuesta = await base.SendAsync(request, ct);
        if (respuesta.StatusCode == HttpStatusCode.Unauthorized && usado is not null)
            Invalidar(usado);
        return respuesta;
    }

    private bool TieneCredenciales(out string? clienteId, out string? secreto)
    {
        clienteId = _configuracion[$"{_prefijo}_CLIENT_ID"];
        secreto = _configuracion[$"{_prefijo}_CLIENT_SECRET"];
        return !string.IsNullOrWhiteSpace(clienteId) && !string.IsNullOrWhiteSpace(secreto);
    }

    private async Task<AuthenticationHeaderValue> ObtenerTokenAsync(CancellationToken ct)
    {
        if (_token is { } vigente && _venceEn > DateTimeOffset.UtcNow)
            return vigente;

        await _bloqueo.WaitAsync(ct);
        try
        {
            if (_token is { } enCache && _venceEn > DateTimeOffset.UtcNow)
                return enCache;

            using var cliente = _clientes.CreateClient(NombreClienteToken);
            var token = await CredencialesDeServicio.ObtenerAsync(cliente, _configuracion, _prefijo, ct);
            _token = token;
            _venceEn = DateTimeOffset.UtcNow.AddMinutes(4);
            return token;
        }
        finally
        {
            _bloqueo.Release();
        }
    }

    private void Invalidar(AuthenticationHeaderValue usado)
    {
        if (string.Equals(_token?.Parameter, usado.Parameter, StringComparison.Ordinal))
        {
            _token = null;
            _venceEn = default;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _bloqueo.Dispose();
        base.Dispose(disposing);
    }
}
