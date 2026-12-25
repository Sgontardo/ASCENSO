using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Gateway.Tests;

/// <summary>Fábrica de pruebas que redirige los 8 clusters de YARP al backend HTTP simulado.</summary>
public sealed class GatewayFactory : WebApplicationFactory<Program>
{
    public static readonly string[] Clusters =
    [
        "postulaciones",
        "evaluacion",
        "programas",
        "desembolsos",
        "gestion-de-becas",
        "comunicaciones",
        "reporteria",
        "administracion"
    ];

    private readonly string _urlBackend;
    private readonly string? _origenesCors;

    public GatewayFactory(string urlBackend, string? origenesCors = null)
    {
        _urlBackend = urlBackend;
        _origenesCors = origenesCors;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuracion) =>
        {
            var valores = new Dictionary<string, string?>();
            foreach (var cluster in Clusters)
            {
                valores[$"ReverseProxy:Clusters:{cluster}:Destinations:principal:Address"] = _urlBackend;
            }

            // Vacío a propósito: valida el origen por defecto http://localhost:3000.
            valores["GATEWAY_CORS_ORIGENES"] = _origenesCors ?? string.Empty;
            configuracion.AddInMemoryCollection(valores);
        });
    }
}
