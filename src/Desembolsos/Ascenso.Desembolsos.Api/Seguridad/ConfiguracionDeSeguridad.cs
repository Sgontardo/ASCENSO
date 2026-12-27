using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace Ascenso.Desembolsos.Api.Seguridad;

public static class ConfiguracionDeSeguridad
{
    public static IServiceCollection AgregarSeguridad(this IServiceCollection services, IConfiguration configuracion)
    {
        var url = configuracion["KEYCLOAK_URL"]?.TrimEnd('/');
        var realm = configuracion["KEYCLOAK_REALM"];
        var audiencia = configuracion["KEYCLOAK_AUDIENCIA"] ?? configuracion["KEYCLOAK_CLIENT_ID"];
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(realm) || string.IsNullOrWhiteSpace(audiencia))
            throw new InvalidOperationException(
                "Falta la configuración de Keycloak para validar los JWT: defina KEYCLOAK_URL, KEYCLOAK_REALM y " +
                "KEYCLOAK_AUDIENCIA (o KEYCLOAK_CLIENT_ID). Ver .env.example.");

        var emisorInterno = $"{url}/realms/{realm}";
        var emisorPublicoCrudo = configuracion["DESEMBOLSOS_KEYCLOAK_ISSUER"];
        if (string.IsNullOrWhiteSpace(emisorPublicoCrudo))
            emisorPublicoCrudo = configuracion["KEYCLOAK_ISSUER"];
        var emisorPublico = emisorPublicoCrudo?.Trim().TrimEnd('/');

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(opciones =>
            {
                opciones.Authority = emisorInterno;
                opciones.Audience = audiencia;
                opciones.RequireHttpsMetadata = url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                opciones.MapInboundClaims = false; // conservar "sub", "amr", "becarioId" tal como vienen
                if (!string.IsNullOrWhiteSpace(emisorPublico))
                    opciones.TokenValidationParameters.ValidIssuers = new[] { emisorInterno, emisorPublico }
                        .Distinct(StringComparer.Ordinal)
                        .ToArray();
                opciones.TokenValidationParameters.NameClaimType = ClaimsDeAscenso.Sujeto;
                opciones.TokenValidationParameters.RoleClaimType = ClaimTypes.Role;
                opciones.Events = new JwtBearerEvents
                {
                    OnTokenValidated = contexto =>
                    {
                        if (contexto.Principal?.Identity is ClaimsIdentity identidad)
                            AgregarRolesDelRealm(identidad);
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddHttpContextAccessor();
        services.AddScoped<Application.Abstracciones.IUsuarioActual, UsuarioActual>();
        var clienteAuditoria = configuracion["DESEMBOLSOS_AUDITORIA_CLIENT_ID"]?.Trim();

        services.AddAuthorization(autorizacion =>
        {
            autorizacion.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();

            autorizacion.AddPolicy(ClaimsDeAscenso.Reportes, p => p.RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolAdministradorFinanciero, "Direccion", "Coordinador")
                .RequireAssertion(c => TieneSegundoFactor(c.User)));
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaBecario, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolBecario)
                .RequireAssertion(contexto => TieneBecarioIdValido(contexto.User)));

            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaAdministradorFinanciero, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolAdministradorFinanciero)
                .RequireAssertion(contexto => TieneSegundoFactor(contexto.User)));

            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaIntegracion, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolIntegracion));

            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaAuditoriaInterna, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolIntegracion)
                .RequireAssertion(contexto => string.IsNullOrWhiteSpace(clienteAuditoria)
                    || contexto.User.Claims.Any(c => c.Type == ClaimsDeAscenso.ClienteAutorizado
                        && string.Equals(c.Value, clienteAuditoria, StringComparison.Ordinal))));

            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaFinanzasOIntegracion, politica => politica
                .RequireAuthenticatedUser()
                .RequireAssertion(contexto =>
                    contexto.User.IsInRole(ClaimsDeAscenso.RolIntegracion) ||
                    (contexto.User.IsInRole(ClaimsDeAscenso.RolAdministradorFinanciero) && TieneSegundoFactor(contexto.User))));

            autorizacion.AddPolicy("AlertasDeRevisionDeSuspension", politica => politica
                .RequireAuthenticatedUser()
                .RequireRole("Coordinador")
                .RequireAssertion(contexto => TieneSegundoFactor(contexto.User)));
        });

        return services;
    }

    public static bool TieneSegundoFactor(ClaimsPrincipal usuario) =>
        usuario.FindAll(ClaimsDeAscenso.MetodosDeAutenticacion)
            .Any(c => string.Equals(c.Value, ClaimsDeAscenso.SegundoFactor, StringComparison.OrdinalIgnoreCase));

    public static bool TieneBecarioIdValido(ClaimsPrincipal usuario) =>
        Guid.TryParse(usuario.FindFirstValue(ClaimsDeAscenso.BecarioId), out var id) && id != Guid.Empty;

    /// <summary>Keycloak entrega los roles dentro de realm_access.roles; los copia como claims de rol.</summary>
    public static void AgregarRolesDelRealm(ClaimsIdentity identidad)
    {
        foreach (var claim in identidad.FindAll(ClaimsDeAscenso.RolesDelRealm).ToList())
        {
            try
            {
                using var json = JsonDocument.Parse(claim.Value);
                if (json.RootElement.ValueKind != JsonValueKind.Object
                    || !json.RootElement.TryGetProperty("roles", out var roles)
                    || roles.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var rol in roles.EnumerateArray()
                    .Where(r => r.ValueKind == JsonValueKind.String)
                    .Select(r => r.GetString())
                    .OfType<string>())
                {
                    identidad.AddClaim(new Claim(ClaimTypes.Role, rol));
                }
            }
            catch (JsonException)
            {
                // Claim realm_access malformado: se ignora sin provocar HTTP 500.
            }
        }
    }
}
