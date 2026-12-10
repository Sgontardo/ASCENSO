using Ascenso.Evaluacion.Infrastructure.Identidad;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Infrastructure.Postulaciones;

/// <summary>
/// Adjunta el JWT <c>client_credentials</c> de Evaluación hacia Postulaciones (Área 1, rol ServicioInterno,
/// RF-37) reutilizando la obtención compartida de <see cref="AutenticacionDeServicio"/>.
/// </summary>
internal sealed class AutenticacionDePostulaciones(IHttpClientFactory clientes, IConfiguration configuracion) : DelegatingHandler
{
    internal const string ClienteIdentidad = AutenticacionDeServicio.ClienteIdentidad;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage solicitud, CancellationToken ct)
    {
        solicitud.Headers.Authorization = await AutenticacionDeServicio.ObtenerAsync(
            clientes, configuracion, AutenticacionDeServicio.PrefijoServicioPostulaciones, "Postulaciones", ct);
        return await base.SendAsync(solicitud, ct);
    }
}
