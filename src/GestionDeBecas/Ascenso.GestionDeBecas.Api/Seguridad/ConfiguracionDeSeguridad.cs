using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace Ascenso.GestionDeBecas.Api.Seguridad;

public static class PoliticasDeAutorizacion
{
    public const string Integracion = "Integracion";

    public static readonly string[] RolesDeIntegracion = ["Integracion", "ServicioInterno"];
}

public static class ConfiguracionDeSeguridad
{
    public static bool TieneSegundoFactor(ClaimsPrincipal usuario) =>
        usuario.Claims.Any(c =>
            c.Type is "amr" or "http://schemas.microsoft.com/claims/authnmethodsreferences"
            && string.Equals(c.Value, "otp", StringComparison.OrdinalIgnoreCase));

    public static IServiceCollection AddSeguridadKeycloak(
        this IServiceCollection services,
        IHostEnvironment ambiente)
    {
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IConfiguration>((options, configuracion) =>
            {
                var autoridad = ResolverAutoridad(configuracion);
                var audienciasCrudas = configuracion["KEYCLOAK_AUDIENCIA"] ?? configuracion["KEYCLOAK_CLIENT_ID"];
                var audiencias = string.IsNullOrWhiteSpace(audienciasCrudas)
                    ? []
                    : audienciasCrudas.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                if (string.IsNullOrWhiteSpace(autoridad) || audiencias.Length == 0)
                    throw new InvalidOperationException("Configure la autoridad y la audiencia de Keycloak.");

                options.Authority = autoridad;
                options.RequireHttpsMetadata = !ambiente.IsDevelopment();
                options.MapInboundClaims = false;
                var emisorPublicoCrudo = configuracion["GESTION_BECAS_KEYCLOAK_ISSUER"];
                if (string.IsNullOrWhiteSpace(emisorPublicoCrudo))
                    emisorPublicoCrudo = configuracion["KEYCLOAK_ISSUER"];
                var emisorPublico = emisorPublicoCrudo?.Trim().TrimEnd('/');
                if (!string.IsNullOrWhiteSpace(emisorPublico))
                    options.TokenValidationParameters.ValidIssuers = new[] { autoridad, emisorPublico }
                        .Distinct(StringComparer.Ordinal)
                        .ToArray();
                options.TokenValidationParameters.ValidateAudience = true;
                options.TokenValidationParameters.ValidAudiences = audiencias;
            }).ValidateOnStart();

        services.AddTransient<IClaimsTransformation, TransformadorDeRolesKeycloak>();

        services.AddHttpContextAccessor();
        services.AddScoped<Application.Seguimiento.IUsuarioActual, UsuarioActual>();
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy("Becario", p => p.RequireAuthenticatedUser().RequireRole("Becario")
                .RequireAssertion(c => Guid.TryParse(c.User.FindFirstValue("sub"), out var id) && id != Guid.Empty))
            .AddPolicy("SuspenderBeca", policy => policy.RequireAuthenticatedUser().RequireRole("Coordinador")
                .RequireAssertion(ctx =>
                    TieneSegundoFactor(ctx.User)
                    && Guid.TryParse(
                        ctx.User.FindFirstValue("sub") ?? ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),
                        out var id)
                    && id != Guid.Empty))
            .AddPolicy("EvaluarPausas", policy => policy.RequireAuthenticatedUser().RequireRole("Coordinador")
                .RequireAssertion(ctx =>
                    TieneSegundoFactor(ctx.User)
                    && Guid.TryParse(
                        ctx.User.FindFirstValue("sub") ?? ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),
                        out var id)
                    && id != Guid.Empty))
            .AddPolicy("ConsultarLineaDeTiempoFundacion", policy => policy.RequireAuthenticatedUser()
                .RequireRole("Coordinador", "Direccion", "AdministradorFinanciero")
                .RequireAssertion(ctx =>
                    TieneSegundoFactor(ctx.User)
                    && Guid.TryParse(
                        ctx.User.FindFirstValue("sub") ?? ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),
                        out var id)
                    && id != Guid.Empty))
            .AddPolicy("AutorizarSolicitudTardia", policy => policy.RequireAuthenticatedUser().RequireRole("Coordinador")
                .RequireAssertion(ctx => TieneSegundoFactor(ctx.User)
                    && Guid.TryParse(ctx.User.FindFirstValue("sub") ?? ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),
                        out var id) && id != Guid.Empty))
            .AddPolicy("DecidirConsecuencia", policy => policy.RequireAuthenticatedUser().RequireRole("Coordinador")
                .RequireAssertion(ctx => TieneSegundoFactor(ctx.User)
                    && Guid.TryParse(ctx.User.FindFirstValue("sub") ?? ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),
                        out var id) && id != Guid.Empty))
            .AddPolicy("RevocarBeca", policy => policy.RequireAuthenticatedUser().RequireRole("Coordinador")
                .RequireAssertion(ctx =>
                    TieneSegundoFactor(ctx.User)
                    && Guid.TryParse(
                        ctx.User.FindFirstValue("sub") ?? ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),
                        out var id)
                    && id != Guid.Empty))
            .AddPolicy(PoliticasDeAutorizacion.Integracion, policy =>
            {
                policy.RequireAuthenticatedUser();
                policy.RequireAssertion(ctx =>
                    PoliticasDeAutorizacion.RolesDeIntegracion.Any(rol =>
                        ctx.User.IsInRole(rol)
                        || ctx.User.Claims.Any(c =>
                            c.Type is ClaimTypes.Role or "role" or "roles"
                            && string.Equals(c.Value, rol, StringComparison.OrdinalIgnoreCase))));
            });

        return services;
    }

    public static void ValidarConfiguracionDeIdentidad(IConfiguration configuracion, IHostEnvironment ambiente)
    {
        if (configuracion.GetValue<bool>("IDENTIDAD_SIMULADO"))
        {
            if (!ambiente.IsDevelopment())
                throw new InvalidOperationException("IDENTIDAD_SIMULADO requiere Development.");
            return;
        }

        if (ambiente.IsDevelopment())
            return;

        var identidadUrl = configuracion["IDENTIDAD_URL"];
        if (!Uri.TryCreate(identidadUrl, UriKind.Absolute, out var url)
            || url.Scheme is not ("http" or "https")
            || url.UserInfo.Length != 0)
            throw new InvalidOperationException(
                "Falta IDENTIDAD_URL o no es una URL http(s) válida sin credenciales: fuera de Development es obligatoria.");
    }

    private static string? ResolverAutoridad(IConfiguration configuracion)
    {
        var explicita = configuracion["KEYCLOAK_AUTHORITY"];
        if (!string.IsNullOrWhiteSpace(explicita))
            return explicita.Trim().TrimEnd('/');

        var url = configuracion["KEYCLOAK_URL"];
        if (string.IsNullOrWhiteSpace(url))
            return null;

        var realm = string.IsNullOrWhiteSpace(configuracion["KEYCLOAK_REALM"])
            ? "ascenso"
            : configuracion["KEYCLOAK_REALM"]!.Trim();

        return $"{url.Trim().TrimEnd('/')}/realms/{realm}";
    }
}

/// <summary>Extrae los roles de <c>realm_access.roles</c> de Keycloak hacia <see cref="ClaimTypes.Role"/>.</summary>
internal sealed class TransformadorDeRolesKeycloak : IClaimsTransformation
{
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity identidad || !identidad.IsAuthenticated)
            return Task.FromResult(principal);

        foreach (var claim in identidad.FindAll("realm_access").ToArray())
        {
            if (string.IsNullOrWhiteSpace(claim.Value))
                continue;

            try
            {
                using var doc = JsonDocument.Parse(claim.Value);
                if (!doc.RootElement.TryGetProperty("roles", out var roles) || roles.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var elemento in roles.EnumerateArray())
                {
                    var rol = elemento.GetString();
                    if (!string.IsNullOrWhiteSpace(rol) && !identidad.HasClaim(ClaimTypes.Role, rol))
                        identidad.AddClaim(new Claim(ClaimTypes.Role, rol));
                }
            }
            catch (JsonException)
            {
                // Ignorar claims malformados.
            }
        }

        return Task.FromResult(principal);
    }
}
