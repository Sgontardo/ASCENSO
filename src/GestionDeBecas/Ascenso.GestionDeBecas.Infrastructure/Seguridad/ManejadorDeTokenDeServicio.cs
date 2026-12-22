using System.Net;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Microsoft.Extensions.Configuration;

namespace Ascenso.GestionDeBecas.Infrastructure.Seguridad;

/// <summary>
/// Adjunta el JWT de servicio (<c>client_credentials</c>) de Gestión de Becas hacia Administración
/// usando <c>GESTION_BECAS_IDENTIDAD_CLIENT_ID</c>/<c>_SECRET</c>. Si las credenciales no están
/// configuradas deja pasar la solicitud sin cabecera <c>Authorization</c>. No reintenta.
/// </summary>
public sealed class ManejadorDeTokenDeServicio : DelegatingHandler
{
    public const string PrefijoIdentidad = "GESTION_BECAS_IDENTIDAD";
    public const string NombreClienteToken = "KeycloakTokenDeServicio";

    private readonly IHttpClientFactory _clientes;
    private readonly IConfiguration _configuracion;
    private readonly string _prefijo;

    public ManejadorDeTokenDeServicio(
        IHttpClientFactory clientes,
        IConfiguration configuracion,
        string prefijo = PrefijoIdentidad)
    {
        _clientes = clientes;
        _configuracion = configuracion;
        _prefijo = prefijo;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (request.Headers.Authorization is null)
        {
            var clienteId = _configuracion[$"{_prefijo}_CLIENT_ID"];
            var secreto = _configuracion[$"{_prefijo}_CLIENT_SECRET"];
            if (!string.IsNullOrWhiteSpace(clienteId) && !string.IsNullOrWhiteSpace(secreto))
            {
                using var clienteToken = _clientes.CreateClient(NombreClienteToken);
                request.Headers.Authorization =
                    await CredencialesDeServicio.ObtenerAsync(clienteToken, _configuracion, _prefijo, ct);
            }
        }

        var respuesta = await base.SendAsync(request, ct);
        if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
            CredencialesDeServicio.Invalidar(_configuracion, _prefijo, request.Headers.Authorization?.Parameter);
        return respuesta;
    }
}
