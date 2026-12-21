using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Ascenso.Postulaciones.Integration.Tests.Apoyo;

/// <summary>
/// La API real (Program.cs) sobre el PostgreSQL de Testcontainers. La validación del JWT es la de producción
/// (JwtBearer); solo cambia el origen de las claves: en lugar de descargarlas de Keycloak, se usa una clave
/// de prueba con la que <see cref="Token"/> firma los tokens.
/// </summary>
public sealed class ApiDePrueba : WebApplicationFactory<Program>
{
    public const string Emisor = "http://keycloak.prueba/realms/ascenso";
    public const string Audiencia = "ascenso-postulaciones";

    private static readonly SymmetricSecurityKey Clave = new(RandomNumberGenerator.GetBytes(32));
    private readonly BaseDeDatosFixture _bd;
    private readonly string? _audiencia;
    private readonly string? _emisorPublico;

    public ApiDePrueba(BaseDeDatosFixture bd) : this(bd, Audiencia, null) { }

    public ApiDePrueba(BaseDeDatosFixture bd, string? audiencia, string? emisorPublico = null)
    {
        _bd = bd;
        _audiencia = audiencia;
        _emisorPublico = emisorPublico;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Postulaciones", _bd.CadenaDeConexion);
        builder.UseSetting("POSTULACIONES_CLAVE_CIFRADO", BaseDeDatosFixture.ClaveDeCifradoDePrueba);
        builder.UseSetting("KEYCLOAK_AUTHORITY", Emisor);
        if (_audiencia is not null)
            builder.UseSetting("KEYCLOAK_AUDIENCE", _audiencia);
        if (_emisorPublico is not null)
            builder.UseSetting("POSTULACIONES_KEYCLOAK_ISSUER", _emisorPublico);
        builder.UseSetting("Hangfire:Habilitado", "false");

        builder.ConfigureTestServices(services =>
        {
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opciones =>
            {
                opciones.Configuration = new OpenIdConnectConfiguration { Issuer = Emisor };
                opciones.TokenValidationParameters.IssuerSigningKey = Clave;
            });
        });
    }

    /// <summary>JWT con la forma de Keycloak: sub, realm_access.roles, email_verified y amr.</summary>
    public static string Token(
        string sub,
        IEnumerable<string> roles,
        bool correoVerificado = true,
        IEnumerable<Guid>? programas = null,
        bool segundoFactor = false,
        string? correoVerificadoTexto = null,
        string? clienteAutorizado = null,
        string? issuer = null,
        string? audiencia = null) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer ?? Emisor,
            Audience = audiencia ?? Audiencia,
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(Clave, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = sub,
                ["realm_access"] = new Dictionary<string, object> { ["roles"] = roles.ToArray() },
                ["email_verified"] = (object?)correoVerificadoTexto ?? correoVerificado,
                ["amr"] = segundoFactor ? new[] { "pwd", "otp" } : new[] { "pwd" },
                ["azp"] = clienteAutorizado ?? "cliente-prueba",
                ["programas_autorizados"] = (programas ?? Array.Empty<Guid>())
                    .Select(p => p.ToString())
                    .ToArray()
            }
        });

    public HttpClient ConToken(string token)
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }

    /// <summary>Cliente autenticado como Postulante con el correo verificado.</summary>
    public HttpClient ComoPostulante(string sub) =>
        ConToken(Token(sub, new[] { "Postulante" }));

    /// <summary>Cliente autenticado como Coordinador de programa (con segundo factor).</summary>
    public HttpClient ComoCoordinador(string sub, params Guid[] programas) =>
        ConToken(Token(sub, new[] { "Coordinador de programa" }, programas: programas, segundoFactor: true));
}
