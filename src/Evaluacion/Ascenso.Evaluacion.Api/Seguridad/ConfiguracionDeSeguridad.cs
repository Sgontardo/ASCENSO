using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Ascenso.Evaluacion.Api.Seguridad;

public static class ConfiguracionDeSeguridad
{
    public const string ConsultaDeEmision = "ConsultaDeEmision";
    /// <summary>
    /// Valida en cada solicitud el JWT emitido por Keycloak (KEYCLOAK_URL, KEYCLOAK_REALM y la audiencia
    /// KEYCLOAK_AUDIENCIA, o KEYCLOAK_CLIENT_ID si no se define) y registra la política del comité (D-A2-06).
    /// </summary>
    public static IServiceCollection AgregarSeguridad(this IServiceCollection services, IConfiguration configuracion)
    {
        var url = configuracion["KEYCLOAK_URL"]?.TrimEnd('/');
        var realm = configuracion["KEYCLOAK_REALM"];
        var audiencia = configuracion["KEYCLOAK_AUDIENCIA"] ?? configuracion["KEYCLOAK_CLIENT_ID"];
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(realm) || string.IsNullOrWhiteSpace(audiencia))
            throw new InvalidOperationException(
                "Falta la configuración de Keycloak para validar los JWT: defina KEYCLOAK_URL, KEYCLOAK_REALM y " +
                "KEYCLOAK_AUDIENCIA (o KEYCLOAK_CLIENT_ID). Ver .env.example.");

        // En Compose el contenedor consulta Keycloak por la red interna (http://keycloak:8080), pero el navegador
        // obtiene el token con el emisor público (http://localhost:8080). Se aceptan ambos emisores exactos;
        // la firma, la audiencia y el vencimiento se siguen validando contra el JWKS de Authority.
        var emisorInterno = $"{url}/realms/{realm}";
        var emisorPublico = (configuracion["EVALUACION_KEYCLOAK_ISSUER"] ?? configuracion["KEYCLOAK_ISSUER"])?.TrimEnd('/');

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(opciones =>
            {
                opciones.Authority = $"{url}/realms/{realm}";
                opciones.Audience = audiencia;
                opciones.RequireHttpsMetadata = url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                opciones.MapInboundClaims = false; // conservar "sub", "amr", "programas" tal como vienen
                if (!string.IsNullOrWhiteSpace(emisorPublico))
                    opciones.TokenValidationParameters.ValidIssuers = new[] { emisorInterno, emisorPublico }
                        .Distinct(StringComparer.Ordinal)
                        .ToArray();
                opciones.TokenValidationParameters.NameClaimType = ClaimsDeAscenso.Sujeto;
                opciones.TokenValidationParameters.RoleClaimType = ClaimTypes.Role;
                opciones.Events = new JwtBearerEvents { OnTokenValidated = AgregarRolesDelRealm };
            });

        services.AddAuthorization(autorizacion =>
        {
            autorizacion.AddPolicy(ConsultaDeEmision, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole("ServicioInterno")
                .RequireAssertion(ctx => configuracion["EVALUACION_RANKING_POSTULACIONES_CLIENT_ID"] is { Length: > 0 } cliente
                    && ctx.User.HasClaim("azp", cliente)));
            // Coordinador o PersonalInterno con 2FA; AdministradorFinanciero queda rechazado (CA-77.8).
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaCoordinadorDelPrograma, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolCoordinador, ClaimsDeAscenso.RolPersonalInterno)
                .RequireAssertion(contexto => TieneSegundoFactor(contexto.User)));

            // HU-23: consultar el ranking y resolver casos límite con Coordinador, Jefatura activa o PersonalInterno (RD-99).
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaCoordinadorOJefaturaDelComite, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolCoordinador, ClaimsDeAscenso.RolMiembroDelComite,
                    ClaimsDeAscenso.RolPersonalInterno)
                .RequireAssertion(contexto => TieneSegundoFactor(contexto.User)));

            // HU-17: el alcance no es un programa sino el dueño de la evaluación, que verifica cada handler (RD-56).
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaEvaluadorDelComite, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolMiembroDelComite, ClaimsDeAscenso.RolPersonalInterno)
                .RequireAssertion(contexto => TieneSegundoFactor(contexto.User)));

            // HU-24 RD-107 y §5.3: eventos con rol Integracion/ServicioInterno o Coordinador con 2FA; nunca anónimo.
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaIntegracionDeEventos, politica => politica
                .RequireAuthenticatedUser()
                .RequireAssertion(contexto =>
                    contexto.User.IsInRole(ClaimsDeAscenso.RolIntegracion)
                    || contexto.User.IsInRole(ClaimsDeAscenso.RolServicioInterno)
                    || (contexto.User.IsInRole(ClaimsDeAscenso.RolCoordinador)
                        && TieneSegundoFactor(contexto.User))));

            // Tarea 5.3 §7.1: Reportería se autentica como M2M Integracion; azp restringido si está configurado.
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaAuditoriaInterna, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolIntegracion)
                .RequireAssertion(contexto =>
                    string.IsNullOrWhiteSpace(configuracion["EVALUACION_AUDITORIA_CLIENT_ID"])
                    || contexto.User.HasClaim("azp", configuracion["EVALUACION_AUDITORIA_CLIENT_ID"]!)));
        });

        return services;
    }

    public static bool TieneSegundoFactor(ClaimsPrincipal usuario) =>
        usuario.FindAll(ClaimsDeAscenso.MetodosDeAutenticacion)
            .Any(c => string.Equals(c.Value, ClaimsDeAscenso.SegundoFactor, StringComparison.OrdinalIgnoreCase));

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
