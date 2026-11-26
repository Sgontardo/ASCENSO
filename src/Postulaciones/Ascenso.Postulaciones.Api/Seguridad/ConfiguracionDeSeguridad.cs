using System.Security.Claims;
using Ascenso.Postulaciones.Infrastructure.Contexto;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Ascenso.Postulaciones.Api.Seguridad;

public static class ClaimsDeAscenso
{
    public const string Sub = "sub";
    public const string EmailVerified = "email_verified";
    public const string Amr = "amr";
    public const string ProgramasAutorizados = "programas_autorizados";
}

public static class PoliticasDeAutorizacion
{
    public const string Postulante = "Postulante";
    public const string CoordinadorDelPrograma = "CoordinadorDelPrograma";
    public const string ServicioInterno = "ServicioInterno";
}

public static class ConfiguracionDeSeguridad
{
    public static IServiceCollection AddSeguridadKeycloak(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = configuration["KEYCLOAK_AUTHORITY"] ?? "http://localhost:8080/realms/ascenso";
                options.Audience = configuration["KEYCLOAK_AUDIENCE"] ?? "ascenso-postulaciones";
                options.RequireHttpsMetadata = false;
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(PoliticasDeAutorizacion.Postulante, p => p
                .RequireAuthenticatedUser()
                .RequireRole("Postulante")
                .RequireClaim(ClaimsDeAscenso.EmailVerified, "true"))
            .AddPolicy(PoliticasDeAutorizacion.CoordinadorDelPrograma, p => p
                .RequireAuthenticatedUser()
                .RequireRole("Coordinador de programa")
                .RequireAssertion(ctx => ctx.User.HasClaim(c => c.Type == ClaimsDeAscenso.Amr && c.Value == "otp")))
            .AddPolicy(PoliticasDeAutorizacion.ServicioInterno, p => p
                .RequireAuthenticatedUser()
                .RequireRole("ServicioInterno"));

        return services;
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
