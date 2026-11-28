using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// API real (Program.cs) sobre el PostgreSQL de Testcontainers, en entorno Development (aplica la migración al
/// arrancar). La validación del JWT es la de producción (JwtBearer); solo cambia el origen de la clave: en lugar de
/// descargarla de Keycloak se usa una clave de prueba con la que <see cref="Token"/> firma. Es el único lugar con
/// autenticación de prueba (design decisión 4). Las pruebas usan datos únicos porque comparten la base.
/// </summary>
public sealed class ApiDePrueba : WebApplicationFactory<Program>
{
    public const string Emisor = "http://keycloak.prueba/realms/ascenso";
    public const string Audiencia = "programas-api";
    private static readonly SymmetricSecurityKey Clave = new(RandomNumberGenerator.GetBytes(32));

    private readonly BaseDeDatosFixture _bd;

    public ApiDePrueba(BaseDeDatosFixture bd) => _bd = bd;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Programas", _bd.CadenaDeConexion);
        builder.UseSetting("KEYCLOAK_URL", "http://keycloak.prueba");
        builder.UseSetting("KEYCLOAK_REALM", "ascenso");
        builder.UseSetting("KEYCLOAK_AUDIENCIA", Audiencia);
        builder.UseSetting("Hangfire:Habilitado", "false");
        builder.ConfigureTestServices(services =>
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opciones =>
            {
                opciones.Configuration = new OpenIdConnectConfiguration { Issuer = Emisor };
                opciones.TokenValidationParameters.IssuerSigningKey = Clave;
                opciones.TokenValidationParameters.ValidIssuer = Emisor;
            }));
    }

    /// <summary>JWT con la forma de Keycloak: sub, realm_access.roles y amr (otp = verificación en dos pasos).</summary>
    public static string Token(
        string tipoDeUsuario,
        bool con2FA = true,
        Guid? usuarioId = null,
        string emisor = Emisor,
        DateTime? expira = null,
        SecurityKey? clave = null)
    {
        var vence = expira ?? DateTime.UtcNow.AddMinutes(10);
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = emisor,
            Audience = Audiencia,
            NotBefore = vence.AddMinutes(-20),
            IssuedAt = vence.AddMinutes(-20),
            Expires = vence,
            SigningCredentials = new SigningCredentials(clave ?? Clave, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = (usuarioId ?? Guid.NewGuid()).ToString(),
                ["realm_access"] = new Dictionary<string, object>
                {
                    ["roles"] = new[] { "default-roles-ascenso", "offline_access", tipoDeUsuario }
                },
                ["amr"] = con2FA ? new[] { "pwd", "otp" } : new[] { "pwd" }
            }
        });
    }

    /// <summary>Cliente HTTP autenticado con un JWT del tipo de usuario dado.</summary>
    public HttpClient Cliente(string tipoDeUsuario, bool con2FA = true, Guid? usuarioId = null)
        => ConToken(Token(tipoDeUsuario, con2FA, usuarioId));

    public HttpClient ConToken(string token)
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }

    /// <summary>
    /// HU-29 (tarea 5.3): registrar un programa exige donantes registrados y activos. Registra uno por la API como
    /// Administrador Financiero con 2FA y devuelve su id.
    /// </summary>
    public async Task<Guid> RegistrarDonanteAsync(string? identificacion = null, string nombre = "Donante de prueba")
    {
        var respuesta = await Cliente("AdministradorFinanciero").PostAsJsonAsync(RutaDonantes, new
        {
            Nombre = nombre,
            Tipo = 1, // Empresa
            Identificacion = identificacion ?? IdentificacionNueva(),
            Contacto = new { Persona = "Ana Pérez", Correo = "ana@empresa.com", Telefono = "0212-5551234" }
        });
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    /// <summary>Ruta de donantes, bajo el prefijo del servicio (cambio técnico, design decisión 5).</summary>
    public const string RutaDonantes = "/api/programas/donantes";

    /// <summary>RIF de empresa válido y distinto en cada llamada.</summary>
    public static string IdentificacionNueva() => "J" + Random.Shared.NextInt64(100_000_000, 1_000_000_000);
}
