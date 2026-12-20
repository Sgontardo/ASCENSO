using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Ascenso.Comunicaciones.Integration.Tests.Seguridad;

/// <summary>
/// RF-29 y RF-32 (CA-62.4, CA-65.2): el portal en http://localhost:3000 conecta con los hubs de SignalR usando
/// credenciales y los encabezados propios de SignalR; los orígenes no autorizados no reciben cabeceras CORS.
/// </summary>
public sealed class CorsSignalRTests
{
    private const string OrigenPermitido = "http://localhost:3000";
    private const string OrigenNoAutorizado = "http://origen-no-autorizado.local";
    private const string CabecerasSignalR = "authorization,content-type,x-correlation-id,x-requested-with,x-signalr-user-agent";

    [Theory]
    [InlineData("/hubs/notificaciones/negotiate")]
    [InlineData("/hubs/consultas/negotiate")]
    public async Task Preflight_desde_el_origen_del_portal_autoriza_credenciales_y_encabezados_SignalR(string ruta)
    {
        using var fabrica = new FabricaDeCors();
        using var solicitud = PeticionPreflight(ruta, OrigenPermitido);

        var respuesta = await fabrica.CreateClient().SendAsync(solicitud);

        respuesta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        Valores(respuesta, "Access-Control-Allow-Origin").Separados.Should().ContainSingle()
            .Which.Should().Be(OrigenPermitido);
        Valores(respuesta, "Access-Control-Allow-Credentials").Separados.Should().ContainSingle()
            .Which.Should().Be("true");
        Valores(respuesta, "Access-Control-Allow-Headers").Separados.Should().Contain(new[]
        {
            "authorization", "content-type", "x-correlation-id", "x-requested-with", "x-signalr-user-agent"
        });
    }

    [Theory]
    [InlineData("/hubs/notificaciones/negotiate")]
    [InlineData("/hubs/consultas/negotiate")]
    public async Task Preflight_desde_origen_no_autorizado_no_autoriza_CORS(string ruta)
    {
        using var fabrica = new FabricaDeCors();
        using var solicitud = PeticionPreflight(ruta, OrigenNoAutorizado);

        var respuesta = await fabrica.CreateClient().SendAsync(solicitud);

        Valores(respuesta, "Access-Control-Allow-Origin").Separados.Should().BeEmpty();
        Valores(respuesta, "Access-Control-Allow-Credentials").Separados.Should().NotContain("true");
    }

    private static HttpRequestMessage PeticionPreflight(string ruta, string origen)
    {
        var solicitud = new HttpRequestMessage(HttpMethod.Options, ruta);
        solicitud.Headers.Add("Origin", origen);
        solicitud.Headers.Add("Access-Control-Request-Method", "POST");
        solicitud.Headers.Add("Access-Control-Request-Headers", CabecerasSignalR);
        return solicitud;
    }

    private static ValoresDeCabecera Valores(HttpResponseMessage respuesta, string cabecera) =>
        new(respuesta.Headers.TryGetValues(cabecera, out var valores) ? valores.ToArray() : Array.Empty<string>());

    /// <summary>El preflight CORS no toca la base de datos ni Hangfire: basta la API real en Development.</summary>
    private sealed class FabricaDeCors : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Comunicaciones",
                "Host=localhost;Port=5432;Database=comunicaciones;Username=prueba;Password=prueba");
            builder.UseSetting("Comunicaciones:AplicarMigracionesAlIniciar", "false");
            builder.UseSetting("Hangfire:Habilitado", "false");
            builder.UseSetting("KEYCLOAK_URL", "http://keycloak.prueba");
            builder.UseSetting("KEYCLOAK_REALM", "ascenso");
            builder.UseSetting("KEYCLOAK_AUDIENCIA", "comunicaciones-api");
            builder.UseSetting("Cors:OrigenesPermitidos:0", OrigenPermitido);
        }
    }

    /// <summary>Cabeceras de respuesta normalizadas a minúsculas y separadas por coma.</summary>
    private readonly record struct ValoresDeCabecera(string[] Valores)
    {
        public string[] Separados => Valores
            .SelectMany(v => v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(v => v.ToLowerInvariant())
            .ToArray();
    }
}
