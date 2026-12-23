using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Ascenso.Comunicaciones.Api.Seguridad;

public static class ConfiguracionDeSeguridad
{
    /// <summary>
    /// Valida en cada solicitud el JWT emitido por Keycloak (KEYCLOAK_URL, KEYCLOAK_REALM y la audiencia
    /// KEYCLOAK_AUDIENCIA, o KEYCLOAK_CLIENT_ID si no se define) y registra las políticas del servicio.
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

        // En Compose el contenedor consulta Keycloak por la red interna (http://keycloak:8080), pero el portal
        // obtiene el token con el emisor público (http://localhost:8080). Se aceptan ambos emisores exactos; la
        // firma, la audiencia y el vencimiento se siguen validando contra el JWKS de Authority.
        var emisorInterno = $"{url}/realms/{realm}";
        var emisorPublico = (configuracion["COMUNICACIONES_KEYCLOAK_ISSUER"] ?? configuracion["KEYCLOAK_ISSUER"])
            ?.TrimEnd('/');

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(opciones =>
            {
                opciones.Authority = emisorInterno;
                opciones.Audience = audiencia;
                opciones.RequireHttpsMetadata = url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                opciones.MapInboundClaims = false; // conservar "sub" y "amr" tal como vienen
                if (!string.IsNullOrWhiteSpace(emisorPublico))
                    opciones.TokenValidationParameters.ValidIssuers = new[] { emisorInterno, emisorPublico }
                        .Distinct(StringComparer.Ordinal)
                        .ToArray();
                opciones.TokenValidationParameters.NameClaimType = ClaimsDeAscenso.Sujeto;
                opciones.TokenValidationParameters.RoleClaimType = ClaimTypes.Role;
                opciones.Events = new JwtBearerEvents
                {
                    OnTokenValidated = AgregarRolesDelRealm,
                    OnMessageReceived = TokenDelHubDeTiempoReal
                };
            });

        services.AddAuthorization(autorizacion =>
        {
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaDireccion, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolDireccion)
                .RequireAssertion(contexto => TieneSegundoFactor(contexto.User)));

            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaPersonal, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(
                    ClaimsDeAscenso.RolDireccion, ClaimsDeAscenso.RolCoordinador, ClaimsDeAscenso.RolAdministradorFinanciero,
                    ClaimsDeAscenso.RolMiembroDelComite, ClaimsDeAscenso.RolPersonalInterno)
                .RequireAssertion(contexto => TieneSegundoFactor(contexto.User)));

            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaServicioInterno, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolIntegracion, ClaimsDeAscenso.RolServicioInterno));

            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaSolicitante, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolPostulante, ClaimsDeAscenso.RolBecario, ClaimsDeAscenso.RolBecarioA));

            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaUsuarioDelPortal, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolesDelPortal));
        });

        return services;
    }

    public static bool TieneSegundoFactor(ClaimsPrincipal usuario) =>
        usuario.FindAll(ClaimsDeAscenso.MetodosDeAutenticacion)
            .Any(c => string.Equals(c.Value, ClaimsDeAscenso.SegundoFactor, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Los WebSockets del navegador no envían el encabezado Authorization: para el hub de notificaciones el JWT llega
    /// en <c>?access_token=</c> (convención de SignalR). Solo se acepta en las rutas <c>/hubs</c>.
    /// </summary>
    private static Task TokenDelHubDeTiempoReal(MessageReceivedContext contexto)
    {
        var token = contexto.Request.Query["access_token"];
        if (!string.IsNullOrEmpty(token) && contexto.HttpContext.Request.Path.StartsWithSegments("/hubs"))
            contexto.Token = token;
        return Task.CompletedTask;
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
