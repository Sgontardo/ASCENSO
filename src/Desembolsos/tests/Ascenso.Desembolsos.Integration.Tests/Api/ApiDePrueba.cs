using System.Net.Http.Headers;
using System.Security.Cryptography;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

/// <summary>Estado de beca controlable: cada prueba define qué responde "Seguimiento".</summary>
public sealed class SeguimientoFalso : IConsultaEstadoBeca
{
    private readonly Dictionary<BecaId, InformacionDeBeca> _becas = new();
    public Exception? Falla { get; set; }

    public void Registrar(BecaId id, BecarioId becario, EstadoDeLaBeca estado) =>
        _becas[id] = new InformacionDeBeca(becario, estado);

    public Task<InformacionDeBeca?> ObtenerAsync(BecaId becaId, CancellationToken ct)
    {
        if (Falla is not null) throw Falla;
        return Task.FromResult(_becas.TryGetValue(becaId, out var info) ? info : null);
    }

    public Task<Result<EstadoBecaParaPagos>> EstadoParaPagosAsync(BecaId becaId, CancellationToken ct)
    {
        if (Falla is not null)
            return Task.FromResult(Result.Fallo<EstadoBecaParaPagos>(CalendarioErrors.EstadoDeBecaNoVerificable));
        if (!_becas.TryGetValue(becaId, out var info))
            return Task.FromResult(Result.Fallo<EstadoBecaParaPagos>(CalendarioErrors.EstadoDeBecaNoVerificable));

        var estado = Enum.Parse<EstadoDeBecaParaCalendario>(info.Estado.ToString());
        return Task.FromResult(Result.Exito(new EstadoBecaParaPagos(becaId, estado)));
    }
}

/// <summary>API real con JwtBearer real: solo cambia la clave de firma, que es en memoria.</summary>
public sealed class ApiDePrueba : WebApplicationFactory<Program>
{
    public const string Emisor = "http://keycloak.prueba/realms/ascenso";
    public const string Audiencia = "desembolsos-api";
    private static readonly SymmetricSecurityKey Clave = new(RandomNumberGenerator.GetBytes(32));

    private readonly PostgresFixture _pg;
    private readonly IReadOnlyDictionary<string, string?> _configuracionExtra;

    public ApiDePrueba(PostgresFixture pg, IReadOnlyDictionary<string, string?>? configuracionExtra = null)
    {
        _pg = pg;
        _configuracionExtra = configuracionExtra ?? new Dictionary<string, string?>();
    }

    public bool LimitarOtp { get; init; }

    public SeguimientoFalso Seguimiento { get; } = new();
    public CapturaDeLogs Logs { get; } = new();
    public ControlDeOtp Otp { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("DESEMBOLSOS_OTP_RATE_LIMIT_HABILITADO", LimitarOtp.ToString());
        builder.UseSetting("DESEMBOLSOS_OTP_RATE_LIMIT_SOLICITUDES", "1");
        builder.UseSetting("DESEMBOLSOS_OTP_RATE_LIMIT_CONFIRMACIONES", "1");
        builder.UseEnvironment("Development");
        builder.ConfigureLogging(l => l.AddProvider(Logs));

        var cs = new NpgsqlConnectionStringBuilder(_pg.CadenaDeConexion);
        builder.UseSetting("POSTGRES_HOST", cs.Host);
        builder.UseSetting("POSTGRES_PORT", cs.Port.ToString());
        builder.UseSetting("POSTGRES_DB", cs.Database);
        builder.UseSetting("POSTGRES_USER", cs.Username);
        builder.UseSetting("POSTGRES_PASSWORD", cs.Password);

        builder.UseSetting("KEYCLOAK_URL", "http://keycloak.prueba");
        builder.UseSetting("KEYCLOAK_REALM", "ascenso");
        builder.UseSetting("KEYCLOAK_AUDIENCIA", Audiencia);
        builder.UseSetting("Hangfire:Habilitado", "false");
        builder.UseSetting("SEGUIMIENTO_SIMULADO", "true");
        builder.UseSetting("AREA7_CALENDARIO_SIMULADO", "true");
        foreach (var (clave, valor) in _configuracionExtra)
            builder.UseSetting(clave, valor);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IConsultaEstadoBeca>();
            services.AddSingleton<IConsultaEstadoBeca>(Seguimiento);

            services.RemoveAll<IServicioOtp>();
            services.AddScoped<ServicioOtpSimulado>();
            services.AddScoped<IServicioOtp>(sp =>
                new OtpControlable(sp.GetRequiredService<ServicioOtpSimulado>(), Otp));

            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opciones =>
            {
                opciones.Configuration = new OpenIdConnectConfiguration { Issuer = Emisor };
                opciones.TokenValidationParameters.IssuerSigningKey = Clave;
                opciones.TokenValidationParameters.ValidIssuer = Emisor;
            });
        });
    }

    public static string Token(
        UsuarioId sujeto, IEnumerable<string> roles, BecarioId? becarioId,
        string? identificacion = "V-12345678", bool segundoFactor = true, string? azp = null)
    {
        var claims = new Dictionary<string, object>
        {
            ["sub"] = sujeto.Valor.ToString(),
            ["realm_access"] = new Dictionary<string, object> { ["roles"] = roles.ToArray() },
            ["amr"] = segundoFactor ? new[] { "pwd", "otp" } : new[] { "pwd" }
        };
        if (becarioId is { } b) claims["becarioId"] = b.Valor.ToString();
        if (identificacion is not null) claims["identificacion"] = identificacion;
        if (azp is not null) claims["azp"] = azp;

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Emisor,
            Audience = Audiencia,
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(Clave, SecurityAlgorithms.HmacSha256),
            Claims = claims
        });
    }

    public HttpClient ConToken(string token)
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }
}
