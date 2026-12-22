using System.Net.Http.Headers;
using System.Security.Cryptography;
using Ascenso.Reporteria.Application.Abstracciones;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Testcontainers.PostgreSql;

namespace Ascenso.Reporteria.Integration.Tests.Apoyo;

/// <summary>
/// La API real (Program.cs) sobre un PostgreSQL de Testcontainers, igual que en el Área 2. La validación del JWT es
/// la de producción; solo cambia el origen de las claves (una clave de prueba en lugar de las de Keycloak).
/// </summary>
public sealed class ApiDePrueba : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Emisor = "http://keycloak.prueba/realms/ascenso";
    public const string Audiencia = "reporteria-api";

    private static readonly SymmetricSecurityKey Clave = new(RandomNumberGenerator.GetBytes(32));

    private readonly PostgreSqlContainer _contenedor = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("reporteria")
        .Build();

    public string CadenaDeConexion => _contenedor.GetConnectionString();

    public AlmacenDeArchivosDePrueba Almacen { get; } = new();

    public Task InitializeAsync() => _contenedor.StartAsync();

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _contenedor.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Reporteria", CadenaDeConexion);
        builder.UseSetting("KEYCLOAK_URL", "http://keycloak.prueba");
        builder.UseSetting("KEYCLOAK_REALM", "ascenso");
        builder.UseSetting("KEYCLOAK_AUDIENCIA", Audiencia);
        builder.UseSetting("Reporteria:AplicarMigracionesAlIniciar", "true");
        builder.UseSetting("Hangfire:Habilitado", "false");
        builder.UseSetting("Autorizacion:UsarSimulado", "true");
        builder.UseSetting("Calendario:UsarSimulado", "true");
        builder.UseSetting("DocumentosDeAuditoria:UsarSimulado", "true");
        builder.UseSetting("Donantes:UsarSimulado", "true");
        builder.UseSetting("AlmacenDeArchivos:UsarSimulado", "true");

        builder.ConfigureTestServices(services =>
        {
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opciones =>
            {
                opciones.Configuration = new OpenIdConnectConfiguration { Issuer = Emisor };
                opciones.TokenValidationParameters.IssuerSigningKey = Clave;
                opciones.TokenValidationParameters.ValidIssuer = Emisor;
            });
            services.RemoveAll<IAlmacenDeArchivos>();
            services.AddSingleton<IAlmacenDeArchivos>(Almacen);
        });
    }

    /// <summary>JWT con la forma de Keycloak: sub, realm_access.roles y amr.</summary>
    public static string Token(IEnumerable<string> roles, Guid sujeto, bool conSegundoFactor = true,
        string? azp = null, string? audiencia = null)
    {
        var claims = new Dictionary<string, object>
        {
            ["sub"] = sujeto.ToString(),
            ["realm_access"] = new Dictionary<string, object> { ["roles"] = roles.ToArray() },
            ["amr"] = conSegundoFactor ? new[] { "pwd", "otp" } : new[] { "pwd" }
        };
        if (azp is not null) claims["azp"] = azp;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Emisor,
            Audience = audiencia ?? Audiencia,
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(Clave, SecurityAlgorithms.HmacSha256),
            Claims = claims
        });
    }

    public HttpClient ClienteDe(string rol, Guid sujeto, bool conSegundoFactor = true, string? azp = null)
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(new[] { rol }, sujeto, conSegundoFactor, azp));
        return cliente;
    }

    /// <summary>Cliente con JWT M2M de cuenta de servicio (rol Integracion, sin amr=otp).</summary>
    public HttpClient ClienteDeServicio()
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            Token(new[] { "Integracion" }, Guid.NewGuid(), conSegundoFactor: false));
        return cliente;
    }
}
