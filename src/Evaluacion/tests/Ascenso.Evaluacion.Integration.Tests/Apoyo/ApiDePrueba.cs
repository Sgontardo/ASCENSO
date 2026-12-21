using System.Net.Http.Headers;
using System.Security.Cryptography;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Infrastructure.Identidad;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Ascenso.Evaluacion.Integration.Tests.Apoyo;

/// <summary>
/// La API real (Program.cs) sobre el PostgreSQL de Testcontainers. La validación del JWT es la de producción
/// (JwtBearer); solo cambia el origen de las claves: en lugar de descargarlas de Keycloak, se usa una clave
/// de prueba con la que <see cref="Token"/> firma los tokens. Este es el único lugar con autenticación de prueba (D-A2-06).
/// </summary>
public sealed class ApiDePrueba : WebApplicationFactory<Program>
{
    /// <summary>Emisor interno del realm: el que ven los servicios dentro de la red de Compose.</summary>
    public const string EmisorInterno = "http://keycloak.prueba/realms/ascenso";

    /// <summary>Alías del emisor interno que usan las pruebas anteriores.</summary>
    public const string Emisor = EmisorInterno;

    /// <summary>Emisor público del navegador (el que trae el token del portal), distinto del interno.</summary>
    public const string EmisorPublico = "http://localhost:8080/realms/ascenso";

    public const string Audiencia = "evaluacion-api";

    /// <summary>Cliente M2M de Reportería autorizado para descargar documentos de auditoría (§7.1).</summary>
    public const string ClienteAuditoria = "reporteria-auditoria";

    private static readonly SymmetricSecurityKey Clave = new(RandomNumberGenerator.GetBytes(32));
    private readonly BaseDeDatosFixture _bd;
    private readonly string? _emisorPublico;

    /// <summary>API con <c>EVALUACION_KEYCLOAK_ISSUER</c> configurado con el emisor público (despliegue en Compose).</summary>
    public ApiDePrueba(BaseDeDatosFixture bd) : this(bd, EmisorPublico) { }

    /// <summary>API sin <c>EVALUACION_KEYCLOAK_ISSUER</c>: solo se acepta el emisor interno del realm.</summary>
    public static ApiDePrueba SinEmisorPublico(BaseDeDatosFixture bd) => new(bd, null);

    private ApiDePrueba(BaseDeDatosFixture bd, string? emisorPublico)
    {
        _bd = bd;
        _emisorPublico = emisorPublico;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Evaluacion", _bd.CadenaDeConexion);
        builder.UseSetting("KEYCLOAK_URL", "http://keycloak.prueba");
        builder.UseSetting("KEYCLOAK_REALM", "ascenso");
        builder.UseSetting("KEYCLOAK_AUDIENCIA", Audiencia);
        if (_emisorPublico is not null)
            builder.UseSetting("EVALUACION_KEYCLOAK_ISSUER", _emisorPublico);
        builder.UseSetting("EVALUACION_RANKING_POSTULACIONES_CLIENT_ID", "postulaciones-prueba");
        builder.UseSetting("EVALUACION_AUDITORIA_CLIENT_ID", ClienteAuditoria);
        builder.UseSetting("Autorizacion:UsarSimulado", "true");
        builder.UseSetting("Keycloak:UsarDirectorioSimulado", "true");
        builder.UseSetting("CatalogoDeCiclos:UsarSimulado", "true");
        builder.UseSetting("CatalogoDePostulaciones:UsarSimulado", "true");
        builder.UseSetting("ConsultaDeExpediente:UsarSimulada", "true");
        builder.UseSetting("CondicionesDelPrograma:UsarSimulado", "true");
        builder.UseSetting("ConflictosDelCoordinador:UsarSimulado", "true");
        builder.UseSetting("Hangfire:Habilitado", "false");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDirectorioDeEvaluadores>();
            services.AddSingleton(_bd.Directorio);
            services.RemoveAll<ICatalogoDeCiclos>();
            services.AddSingleton(_bd.Catalogo);
            services.RemoveAll<ICatalogoDePostulaciones>();
            services.AddSingleton<ICatalogoDePostulaciones>(_bd.Postulaciones);
            services.RemoveAll<ICondicionesDelPrograma>();
            services.AddSingleton<ICondicionesDelPrograma>(_bd.Condiciones);
            services.RemoveAll<IConflictosDelCoordinador>();
            services.AddSingleton(_bd.ConflictosDelCoordinador);

            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opciones =>
            {
                opciones.Configuration = new OpenIdConnectConfiguration { Issuer = EmisorInterno };
                opciones.TokenValidationParameters.IssuerSigningKey = Clave;
            });
        });
    }

    /// <summary>JWT con la forma de Keycloak: sub, realm_access.roles, programas y amr.</summary>
    public static string Token(
        UsuarioId usuario, IEnumerable<string> roles, IEnumerable<ProgramaId> programas, bool conSegundoFactor = true,
        string? clienteAutorizado = null, string emisor = Emisor) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = emisor,
            Audience = Audiencia,
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(Clave, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = usuario.Valor.ToString(),
                ["azp"] = clienteAutorizado ?? "web-prueba",
                ["realm_access"] = new Dictionary<string, object> { ["roles"] = roles.ToArray() },
                ["programas"] = programas.Select(p => p.Valor.ToString()).ToArray(),
                ["amr"] = conSegundoFactor ? new[] { "pwd", "otp" } : new[] { "pwd" }
            }
        });

    /// <summary>Cliente HTTP autenticado como Coordinador de los programas dados.</summary>
    public HttpClient ComoCoordinador(params ProgramaId[] programas) =>
        ConToken(Token(UsuarioId.Nuevo(), new[] { "Coordinador" }, programas));

    /// <summary>Configura un override de autorización simulada para el usuario indicado.</summary>
    public void ConfigurarAutorizacion(
        Guid usuarioId,
        IEnumerable<string> permisos,
        string alcance = "Todos",
        IEnumerable<Guid>? programas = null,
        bool activo = true,
        string tipo = "PersonalInterno") =>
        Services.GetRequiredService<AutorizacionSimulada>()
            .Configurar(usuarioId, permisos, alcance, programas, activo, tipo);

    public void RevocarPermiso(Guid usuarioId, string permiso) =>
        Services.GetRequiredService<AutorizacionSimulada>().Revocar(usuarioId, permiso);

    public void DesactivarUsuario(Guid usuarioId) =>
        Services.GetRequiredService<AutorizacionSimulada>().Desactivar(usuarioId);

    public void RestablecerAutorizacion(Guid usuarioId) =>
        Services.GetRequiredService<AutorizacionSimulada>().Restablecer(usuarioId);

    public HttpClient ConToken(string token)
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }
}
