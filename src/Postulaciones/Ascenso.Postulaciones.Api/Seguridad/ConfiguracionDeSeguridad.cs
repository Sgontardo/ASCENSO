using System.Security.Claims;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Infrastructure.Contexto;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Ascenso.Postulaciones.Api.Seguridad;

public static class ClaimsDeAscenso
{
    public const string Sub = "sub";
    public const string EmailVerified = "email_verified";
    public const string Amr = "amr";
    public const string ProgramasAutorizados = "programas_autorizados";
    public const string RolesDelRealm = "realm_access";
}

public static class PoliticasDeAutorizacion
{
    public const string Postulante = "Postulante";
    public const string CoordinadorDelPrograma = "CoordinadorDelPrograma";
    public const string ServicioInterno = "ServicioInterno";
    public const string ExpedientesDeEvaluacion = "ExpedientesDeEvaluacion";
    public const string ListarDocumentos = "ListarDocumentos";
    public const string SolicitarEnlaceDocumental = "SolicitarEnlaceDocumental";
    public const string LecturaDeCiclos = "LecturaDeCiclos";
    public const string ReprocesarCierre = "ReprocesarCierre";
    public const string PersonalConSegundoFactor = "PersonalConSegundoFactor";
    public const string BusquedaDePostulantes = "BusquedaDePostulantes";
}

public static class ConfiguracionDeSeguridad
{
    private const string RolPostulante = "Postulante";
    private const string RolServicioInterno = "ServicioInterno";
    private static readonly string[] RolesDeCoordinador = ["Coordinador de programa", "Coordinador"];

    private static readonly string[] RolesConSegundoFactor =
    {
        "Coordinador de programa", "Coordinador", "MiembroDelComite", "Direccion",
        "AdministradorFinanciero", "PersonalInterno"
    };

    public static IServiceCollection AddSeguridadKeycloak(this IServiceCollection services, IConfiguration configuration)
    {
        var autoridad = configuration["KEYCLOAK_AUTHORITY"] ?? "http://localhost:8080/realms/ascenso";
        var audiencia = configuration["KEYCLOAK_AUDIENCE"] ?? "postulaciones-api";
        var emisorPublico = configuration["POSTULACIONES_KEYCLOAK_ISSUER"];
        var emisores = new[] { autoridad.TrimEnd('/'), emisorPublico?.Trim().TrimEnd('/') }
            .Where(emisor => !string.IsNullOrWhiteSpace(emisor))
            .Select(emisor => emisor!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = autoridad;
                options.Audience = audiencia;
                options.RequireHttpsMetadata = autoridad.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                options.MapInboundClaims = false; // conservar "sub", "amr" y "realm_access" tal como vienen
                options.TokenValidationParameters.ValidIssuer = null;
                options.TokenValidationParameters.ValidIssuers = emisores;
                options.TokenValidationParameters.NameClaimType = ClaimsDeAscenso.Sub;
                options.TokenValidationParameters.RoleClaimType = ClaimTypes.Role;
                options.Events = new JwtBearerEvents { OnTokenValidated = AgregarRolesDelRealm };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(PoliticasDeAutorizacion.Postulante, p => p
                .RequireAuthenticatedUser()
                .RequireRole(RolPostulante)
                .RequireAssertion(ctx => TieneCorreoVerificado(ctx.User)))
            .AddPolicy(PoliticasDeAutorizacion.CoordinadorDelPrograma, p => p
                .RequireAuthenticatedUser()
                .RequireRole(RolesDeCoordinador)
                .RequireAssertion(ctx => TieneSegundoFactorDeCoordinacion(ctx.User)))
            .AddPolicy(PoliticasDeAutorizacion.ListarDocumentos, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => PuedeListarDocumentos(ctx.User)))
            // La lectura limita el alcance interno a Evaluación y conserva el 404 para otros clientes.
            .AddPolicy(PoliticasDeAutorizacion.SolicitarEnlaceDocumental, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => PuedeListarDocumentos(ctx.User) || ctx.User.IsInRole(RolServicioInterno)))
            .AddPolicy(PoliticasDeAutorizacion.PersonalConSegundoFactor, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => EsPersonalConSegundoFactor(ctx.User)))
            .AddPolicy(PoliticasDeAutorizacion.BusquedaDePostulantes, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => ctx.User.IsInRole("ServicioInterno")
                    || EsPersonalConSegundoFactor(ctx.User)))
            .AddPolicy(PoliticasDeAutorizacion.LecturaDeCiclos, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => ctx.User.IsInRole("ServicioInterno")
                    || ((ctx.User.IsInRole("Coordinador de programa") || ctx.User.IsInRole("Coordinador"))
                        && TieneSegundoFactor(ctx.User))))
            .AddPolicy(PoliticasDeAutorizacion.ReprocesarCierre, p => p
                .RequireAuthenticatedUser()
                .RequireRole("ServicioInterno")
                .RequireAssertion(ctx => configuration["POSTULACIONES_SOPORTE_CLIENT_ID"] is { Length: > 0 } cliente
                    && ctx.User.HasClaim("azp", cliente)))
            .AddPolicy(PoliticasDeAutorizacion.ExpedientesDeEvaluacion, p => p
                .RequireAuthenticatedUser()
                .RequireRole("ServicioInterno")
                .RequireAssertion(ctx => configuration["POSTULACIONES_EVALUACION_CLIENT_ID"] is { Length: > 0 } cliente
                    && ctx.User.HasClaim("azp", cliente)))
            .AddPolicy(PoliticasDeAutorizacion.ServicioInterno, p => p
                .RequireAuthenticatedUser()
                .RequireRole(RolServicioInterno));

        return services;
    }

    internal static AccesoDocumental ObtenerAccesoDocumental(ClaimsPrincipal usuario, string? cuentaId,
        string? clienteDeEvaluacion = null) =>
        new(cuentaId ?? "", EsPostulanteVerificado(usuario), EsCoordinadorConSegundoFactor(usuario),
            EsClienteDeEvaluacion(usuario, clienteDeEvaluacion));

    private static bool PuedeListarDocumentos(ClaimsPrincipal usuario) =>
        EsPostulanteVerificado(usuario) || EsCoordinadorConSegundoFactor(usuario);

    private static bool EsPostulanteVerificado(ClaimsPrincipal usuario) =>
        usuario.IsInRole(RolPostulante) && TieneCorreoVerificado(usuario);

    private static bool EsCoordinadorConSegundoFactor(ClaimsPrincipal usuario) =>
        RolesDeCoordinador.Any(usuario.IsInRole) && TieneSegundoFactorDeCoordinacion(usuario);

    private static bool EsClienteDeEvaluacion(ClaimsPrincipal usuario, string? clienteDeEvaluacion) =>
        !string.IsNullOrWhiteSpace(clienteDeEvaluacion) && usuario.IsInRole(RolServicioInterno)
        && usuario.HasClaim("azp", clienteDeEvaluacion);

    private static bool TieneCorreoVerificado(ClaimsPrincipal usuario) =>
        string.Equals(usuario.FindFirst(ClaimsDeAscenso.EmailVerified)?.Value, "true", StringComparison.OrdinalIgnoreCase);

    private static bool TieneSegundoFactorDeCoordinacion(ClaimsPrincipal usuario) =>
        usuario.HasClaim(c => c.Type == ClaimsDeAscenso.Amr && c.Value == "otp");

    private static bool TieneSegundoFactor(ClaimsPrincipal usuario) =>
        usuario.HasClaim(ClaimsDeAscenso.Amr, "otp");

    private static bool EsPersonalConSegundoFactor(ClaimsPrincipal usuario) =>
        TieneSegundoFactor(usuario) && RolesConSegundoFactor.Any(usuario.IsInRole);

    /// <summary>Keycloak envía los roles dentro de "realm_access.roles"; se convierten en claims de rol.</summary>
    private static Task AgregarRolesDelRealm(TokenValidatedContext contexto)
    {
        if (contexto.Principal?.Identity is not ClaimsIdentity identidad)
            return Task.CompletedTask;

        foreach (var claim in identidad.FindAll(ClaimsDeAscenso.RolesDelRealm).ToList())
        {
            using var json = JsonDocument.Parse(claim.Value);
            if (!json.RootElement.TryGetProperty("roles", out var roles) || roles.ValueKind != JsonValueKind.Array)
                continue;

            foreach (var rol in roles.EnumerateArray().Select(r => r.GetString()).OfType<string>())
                identidad.AddClaim(new Claim(ClaimTypes.Role, rol));
        }

        return Task.CompletedTask;
    }
}

public sealed class ContextoDeUsuarioMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ContextoDeUsuario usuario)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            usuario.CuentaId = context.User.FindFirstValue(ClaimsDeAscenso.Sub)
                ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            usuario.CorreoVerificado = string.Equals(
                context.User.FindFirstValue(ClaimsDeAscenso.EmailVerified),
                "true",
                StringComparison.OrdinalIgnoreCase);
            usuario.EsPostulante = context.User.IsInRole("Postulante");
            usuario.EsCoordinador = context.User.IsInRole("Coordinador de programa")
                || context.User.IsInRole("Coordinador");
            usuario.ProgramasAutorizados = context.User.FindAll(ClaimsDeAscenso.ProgramasAutorizados)
                .Select(c => Guid.TryParse(c.Value, out var g) ? g : Guid.Empty)
                .Where(g => g != Guid.Empty)
                .ToArray();
            usuario.Roles = context.User.FindAll(ClaimTypes.Role)
                .Select(c => c.Value)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            usuario.TieneSegundoFactor = context.User.HasClaim(ClaimsDeAscenso.Amr, "otp");
        }

        await next(context);
    }
}
