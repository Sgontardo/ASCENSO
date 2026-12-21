using System.Net.Http.Headers;
using System.Security.Cryptography;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Infrastructure.Autorizacion;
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

namespace Ascenso.Comunicaciones.Integration.Tests.Apoyo;

/// <summary>
/// La API real (Program.cs) sobre un PostgreSQL de Testcontainers, igual que en el Área 2. La validación del JWT es
/// la de producción; solo cambia el origen de las claves (una clave de prueba en lugar de las de Keycloak).
/// El correo se reemplaza por <see cref="CanalDeCorreoDePrueba"/> para poder simular fallas del proveedor.
/// </summary>
public sealed class ApiDePrueba : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Emisor = "http://keycloak.prueba/realms/ascenso";
    public const string Audiencia = "comunicaciones-api";

    /// <summary>Postulante del directorio simulado con correo (su cuenta es la misma id).</summary>
    public static readonly Guid PostulanteConCorreo = Guid.NewGuid();

    /// <summary>Programa del directorio simulado con su Coordinador responsable.</summary>
    public static readonly Guid ProgramaConCoordinador = Guid.NewGuid();
    public static readonly Guid CoordinadorDelPrograma = Guid.NewGuid();

    /// <summary>Usuarios del directorio simulado por rol (consultas derivadas y avisos a la Dirección, HU-66).</summary>
    public static readonly Guid AdministradorFinanciero = Guid.NewGuid();
    public static readonly Guid SegundoFinanciero = Guid.NewGuid();
    public static readonly Guid UsuarioDeDireccion = Guid.NewGuid();

    private static readonly SymmetricSecurityKey Clave = new(RandomNumberGenerator.GetBytes(32));

    private readonly PostgreSqlContainer _contenedor = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("comunicaciones")
        .Build();

    public CanalDeCorreoDePrueba Correo { get; } = new();

    public string CadenaDeConexion => _contenedor.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _contenedor.StartAsync();
        Services.GetRequiredService<AutorizacionSimulada>().Asignar(CoordinadorDelPrograma, ProgramaConCoordinador);
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _contenedor.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Comunicaciones", CadenaDeConexion);
        builder.UseSetting("KEYCLOAK_URL", "http://keycloak.prueba");
        builder.UseSetting("KEYCLOAK_REALM", "ascenso");
        builder.UseSetting("KEYCLOAK_AUDIENCIA", Audiencia);
        builder.UseSetting("Comunicaciones:AplicarMigracionesAlIniciar", "true");
        builder.UseSetting("Hangfire:Habilitado", "false");
        builder.UseSetting("Notificaciones:MaximoDeIntentos", "1");
        builder.UseSetting("DirectorioDeDestinatarios:UsarSimulado", "true");
        builder.UseSetting("Autorizacion:UsarSimulado", "true");
        builder.UseSetting("DirectorioSimulado:Contactos:0:Id", PostulanteConCorreo.ToString());
        builder.UseSetting("DirectorioSimulado:Contactos:0:Nombre", "Postulante de prueba");
        builder.UseSetting("DirectorioSimulado:Contactos:0:Correo", "postulante@prueba.test");
        builder.UseSetting($"DirectorioSimulado:Coordinadores:{ProgramaConCoordinador}", CoordinadorDelPrograma.ToString());
        builder.UseSetting("DirectorioSimulado:Roles:AdministradorFinanciero:0", AdministradorFinanciero.ToString());
        builder.UseSetting("DirectorioSimulado:Roles:AdministradorFinanciero:1", SegundoFinanciero.ToString());
        builder.UseSetting("DirectorioSimulado:Roles:Direccion:0", UsuarioDeDireccion.ToString());

        builder.ConfigureTestServices(services =>
        {
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opciones =>
            {
                opciones.Configuration = new OpenIdConnectConfiguration { Issuer = Emisor };
                opciones.TokenValidationParameters.IssuerSigningKey = Clave;
                opciones.TokenValidationParameters.ValidIssuer = Emisor;
            });
            services.RemoveAll<ICanalDeEnvio>();
            services.AddSingleton<ICanalDeEnvio>(Correo);
        });
    }

    /// <summary>JWT con la forma de Keycloak: sub, realm_access.roles y amr.</summary>
    public static string Token(IEnumerable<string> roles, bool conSegundoFactor = true, Guid? sujeto = null) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Emisor,
            Audience = Audiencia,
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(Clave, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = (sujeto ?? Guid.NewGuid()).ToString(),
                ["realm_access"] = new Dictionary<string, object> { ["roles"] = roles.ToArray() },
                ["amr"] = conSegundoFactor ? new[] { "pwd", "otp" } : new[] { "pwd" }
            }
        });

    public HttpClient ClienteDe(string rol, bool conSegundoFactor = true, Guid? sujeto = null)
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", Token(new[] { rol }, conSegundoFactor, sujeto));
        return cliente;
    }
}

/// <summary>Correo de prueba: guarda lo enviado o falla como un proveedor caído.</summary>
public sealed class CanalDeCorreoDePrueba : ICanalDeEnvio
{
    public Canal Canal => Canal.Correo;

    public bool Fallar { get; set; }

    public List<Guid> Enviadas { get; } = new();

    public Task<Result> EnviarAsync(Notificacion notificacion, string titulo, CancellationToken ct = default)
    {
        if (Fallar)
            return Task.FromResult(Result.Fallo(new Error("Integracion.SmtpNoDisponible", "El servidor de correo no responde.")));
        lock (Enviadas)
            Enviadas.Add(notificacion.Id.Valor);
        return Task.FromResult(Result.Exito());
    }
}
