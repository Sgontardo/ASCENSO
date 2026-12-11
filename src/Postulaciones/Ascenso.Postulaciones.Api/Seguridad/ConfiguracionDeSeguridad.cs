using System.Security.Claims;
using System.Text.Json;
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
    public const string LecturaDeCiclos = "LecturaDeCiclos";
    public const string ReprocesarCierre = "ReprocesarCierre";
}

public static class ConfiguracionDeSeguridad
{
    public static IServiceCollection AddSeguridadKeycloak(this IServiceCollection services, IConfiguration configuration)
    {
        var autoridad = configuration["KEYCLOAK_AUTHORITY"] ?? "http://localhost:8080/realms/ascenso";
        var audiencia = configuration["KEYCLOAK_AUDIENCE"] ?? "ascenso-postulaciones";
        var emisorPublico = configuration["POSTULACIONES_KEYCLOAK_ISSUER"];

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = autoridad;
                options.Audience = audiencia;
                options.RequireHttpsMetadata = autoridad.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                options.MapInboundClaims = false; // conservar "sub", "amr" y "realm_access" tal como vienen
                if (!string.IsNullOrWhiteSpace(emisorPublico))
                    options.TokenValidationParameters.ValidIssuer = emisorPublico;
                options.TokenValidationParameters.NameClaimType = ClaimsDeAscenso.Sub;
                options.TokenValidationParameters.RoleClaimType = ClaimTypes.Role;
                options.Events = new JwtBearerEvents { OnTokenValidated = AgregarRolesDelRealm };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(PoliticasDeAutorizacion.Postulante, p => p
                .RequireAuthenticatedUser()
                .RequireRole("Postulante")
                .RequireAssertion(ctx => string.Equals(
                    ctx.User.FindFirst(ClaimsDeAscenso.EmailVerified)?.Value,
                    "true",
                    StringComparison.OrdinalIgnoreCase)))
            .AddPolicy(PoliticasDeAutorizacion.CoordinadorDelPrograma, p => p
                .RequireAuthenticatedUser()
                .RequireRole("Coordinador de programa", "Coordinador")
                .RequireAssertion(ctx => ctx.User.HasClaim(c => c.Type == ClaimsDeAscenso.Amr && c.Value == "otp")))
            .AddPolicy(PoliticasDeAutorizacion.LecturaDeCiclos, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => ctx.User.IsInRole("ServicioInterno")
                    || (ctx.User.IsInRole("Coordinador de programa")
                        && ctx.User.HasClaim(ClaimsDeAscenso.Amr, "otp"))))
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
                .RequireRole("ServicioInterno"));

        return services;
    }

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
            usuario.EsCoordinador = context.User.IsInRole("Coordinador de programa");
            usuario.ProgramasAutorizados = context.User.FindAll(ClaimsDeAscenso.ProgramasAutorizados)
                .Select(c => Guid.TryParse(c.Value, out var g) ? g : Guid.Empty)
                .Where(g => g != Guid.Empty)
                .ToArray();
        }

        await next(context);
    }
}
