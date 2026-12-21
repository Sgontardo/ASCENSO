using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Programas.Configurar;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ascenso.Programas.Infrastructure.Adapters;

/// <summary>
/// Resuelve el contacto de un usuario interno en Administración (Área 7):
/// <c>GET {AREA7_ADMINISTRACION_URL ?? AREA7_AUTORIZACION_URL}/internos/usuarios/{id}/contacto</c>. Sin URL,
/// respuesta no exitosa o datos incompletos devuelve null para que el handler responda 503 (nunca inventa correo).
/// </summary>
public sealed class ConsultaContactoUsuarioHttp : IConsultaContactoUsuario
{
    public const string NombreCliente = "ContactoUsuarioAdministracion";
    public const string PrefijoCredenciales = "PROGRAMAS_ADMINISTRACION";

    private readonly HttpClient _http;
    private readonly IConfiguration _configuracion;
    private readonly ILogger<ConsultaContactoUsuarioHttp>? _logger;

    public ConsultaContactoUsuarioHttp(HttpClient http, IConfiguration configuracion,
        ILogger<ConsultaContactoUsuarioHttp>? logger = null)
    {
        _http = http;
        _configuracion = configuracion;
        _logger = logger;
    }

    public async Task<ContactoDeUsuario?> ObtenerAsync(Guid usuarioId, CancellationToken ct = default)
    {
        try
        {
            var urlConfigurada = _configuracion["AREA7_ADMINISTRACION_URL"];
            var urlBase = (!string.IsNullOrWhiteSpace(urlConfigurada)
                ? urlConfigurada
                : _configuracion["AREA7_AUTORIZACION_URL"])?.Trim();
            Uri? destino;
            if (!string.IsNullOrWhiteSpace(urlBase))
            {
                if (!Uri.TryCreate(urlBase.TrimEnd('/') + "/", UriKind.Absolute, out var baseUri)
                    || baseUri.Scheme is not ("http" or "https") || baseUri.UserInfo.Length != 0)
                    return null;
                destino = new Uri(baseUri, $"internos/usuarios/{usuarioId}/contacto");
            }
            else if (_http.BaseAddress is { } baseAddress)
            {
                destino = new Uri(baseAddress, $"internos/usuarios/{usuarioId}/contacto");
            }
            else
            {
                return null;
            }

            using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limite.CancelAfter(TimeSpan.FromSeconds(5));
            using var solicitud = new HttpRequestMessage(HttpMethod.Get, destino);
            var prefijo = PrefijoCredenciales;
            if (!string.IsNullOrWhiteSpace(_configuracion[$"{prefijo}_CLIENT_ID"])
                && !string.IsNullOrWhiteSpace(_configuracion[$"{prefijo}_CLIENT_SECRET"]))
            {
                solicitud.Headers.Authorization = await CredencialesDeServicio.ObtenerAsync(
                    _http, _configuracion, prefijo, limite.Token);
            }

            using var respuesta = await _http.SendAsync(solicitud, limite.Token);
            if (!respuesta.IsSuccessStatusCode)
            {
                _logger?.LogWarning("Administración respondió {Estado} al consultar el contacto de {Usuario}.",
                    respuesta.StatusCode, usuarioId);
                return null;
            }

            var contacto = await respuesta.Content.ReadFromJsonAsync<ContactoRemoto>(cancellationToken: limite.Token);
            if (contacto is null || string.IsNullOrWhiteSpace(contacto.Nombre) || string.IsNullOrWhiteSpace(contacto.Correo))
                return null;

            return new ContactoDeUsuario(usuarioId, contacto.Nombre.Trim(), contacto.Correo.Trim());
        }
        catch (Exception ex) when (!ct.IsCancellationRequested
            && ex is HttpRequestException or OperationCanceledException or JsonException
                or NotSupportedException or InvalidOperationException)
        {
            _logger?.LogWarning(ex, "No se pudo consultar el contacto de {Usuario} en Administración.", usuarioId);
            return null;
        }
    }

    private sealed record ContactoRemoto(Guid UsuarioId, string? Nombre, string? Correo);
}

/// <summary>Contacto determinista de desarrollo/pruebas cuando no hay URL de Administración configurada.</summary>
public sealed class ConsultaContactoUsuarioSimulada : IConsultaContactoUsuario
{
    public Task<ContactoDeUsuario?> ObtenerAsync(Guid usuarioId, CancellationToken ct = default)
        => Task.FromResult<ContactoDeUsuario?>(new ContactoDeUsuario(
            usuarioId, $"Coordinador {usuarioId:N}", $"coordinador-{usuarioId:N}@ascenso.test"));
}
