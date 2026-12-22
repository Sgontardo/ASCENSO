using System.Net.Http.Headers;
using System.Security.Cryptography;
using Ascenso.Administracion.Application.Verificacion;
using Ascenso.Administracion.Domain.Comun;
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

namespace Ascenso.Administracion.Integration.Tests.Apoyo;

/// <summary>
/// La API real (Program.cs) sobre un PostgreSQL de Testcontainers, igual que en el Área 2. La validación del JWT es
/// la de producción; solo cambia el origen de las claves (una clave de prueba en lugar de las de Keycloak).
/// </summary>
public sealed class ApiDePrueba : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Emisor = "http://keycloak.prueba/realms/ascenso";
    public const string Audiencia = "administracion-api";

    private static readonly SymmetricSecurityKey Clave = new(RandomNumberGenerator.GetBytes(32));

    private readonly PostgreSqlContainer _contenedor = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("administracion")
        .Build();

    /// <summary>Personal del directorio simulado (HU-79): un Coordinador y un usuario de Dirección activos.</summary>
    public static readonly Guid CoordinadorActivo = Guid.Parse("11111111-0000-0000-0000-000000000c00");
    /// <summary>Cuenta de becario que ya existe en el proveedor de identidad simulado (CA-75.2).</summary>
    public const string CorreoDeBecario = "becaria@prueba.test";

    public static readonly Guid DireccionActiva = Guid.Parse("11111111-0000-0000-0000-000000000d00");

    /// <summary>Buzón de prueba: guarda el último código enviado a cada correo.</summary>
    public BuzonDeCodigos Codigos { get; } = new();

    public string CadenaDeConexion => _contenedor.GetConnectionString();

    public Task InitializeAsync() => _contenedor.StartAsync();

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _contenedor.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Administracion", CadenaDeConexion);
        builder.UseSetting("KEYCLOAK_URL", "http://keycloak.prueba");
        builder.UseSetting("KEYCLOAK_REALM", "ascenso");
        builder.UseSetting("KEYCLOAK_AUDIENCIA", Audiencia);
        builder.UseSetting("Administracion:AplicarMigracionesAlIniciar", "true");
        builder.UseSetting("UsoDePeriodo:UsarSimulado", "true");
        builder.UseSetting("Hangfire:Habilitado", "false");
        builder.UseSetting("Autorizacion:PermitirPersonalSinAlta", "true");
        builder.UseSetting("DirectorioDePersonal:UsarSimulado", "true");
        builder.UseSetting("DirectorioDePersonalSimulado:Usuarios:0:UsuarioId", CoordinadorActivo.ToString());
        builder.UseSetting("DirectorioDePersonalSimulado:Usuarios:0:Rol", "Coordinador");
        builder.UseSetting("DirectorioDePersonalSimulado:Usuarios:1:UsuarioId", DireccionActiva.ToString());
        builder.UseSetting("DirectorioDePersonalSimulado:Usuarios:1:Rol", "Direccion");

        builder.UseSetting("DirectorioDeCuentas:UsarSimulado", "true");
        builder.UseSetting("ProveedorDeIdentidad:UsarSimulado", "true");
        builder.UseSetting("ProveedorDeIdentidadSimulado:Cuentas:0:Correo", CorreoDeBecario);
        builder.UseSetting("ProveedorDeIdentidadSimulado:Cuentas:0:Rol", "Becario");

        builder.ConfigureTestServices(services =>
        {
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opciones =>
            {
                opciones.Configuration = new OpenIdConnectConfiguration { Issuer = Emisor };
                opciones.TokenValidationParameters.IssuerSigningKey = Clave;
                opciones.TokenValidationParameters.ValidIssuer = Emisor;
            });
            services.RemoveAll<IEnvioDeCodigo>();
            services.AddSingleton<IEnvioDeCodigo>(Codigos);
        });
    }

    /// <summary>JWT con la forma de Keycloak: sub, realm_access.roles y amr.</summary>
    public static string Token(IEnumerable<string> roles, bool conSegundoFactor = true, Guid? sujeto = null,
        string? azp = null, string? audiencia = null)
    {
        var claims = new Dictionary<string, object>
        {
            ["sub"] = (sujeto ?? Guid.NewGuid()).ToString(),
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

    public HttpClient ClienteDe(string rol, bool conSegundoFactor = true, Guid? sujeto = null, string? azp = null)
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", Token(new[] { rol }, conSegundoFactor, sujeto, azp));
        return cliente;
    }

    /// <summary>Cliente con JWT M2M de cuenta de servicio (rol Integracion, sin amr=otp).</summary>
    public HttpClient ClienteDeServicio()
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", Token(new[] { "Integracion" }, conSegundoFactor: false));
        return cliente;
    }
}

/// <summary>Envío de códigos de prueba: en lugar de un correo, lo deja a mano de la prueba.</summary>
public sealed class BuzonDeCodigos : IEnvioDeCodigo
{
    private readonly Dictionary<string, string> _ultimos = new();

    public string UltimoPara(string correo)
    {
        lock (_ultimos)
            return _ultimos[correo];
    }

    public Task<Result> EnviarAsync(string correo, string codigo, string operacion, DateTimeOffset venceEn, CancellationToken ct = default)
    {
        lock (_ultimos)
            _ultimos[correo] = codigo;
        return Task.FromResult(Result.Exito());
    }
}
