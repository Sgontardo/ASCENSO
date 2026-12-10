using System.Security.Claims;
using System.Text.Json;
using Ascenso.Programas.Application.Autorizacion;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Ascenso.Programas.Api.Seguridad;

/// <summary>
/// Valida en cada solicitud el JWT emitido por Keycloak (KEYCLOAK_URL, KEYCLOAK_REALM y la audiencia
/// KEYCLOAK_AUDIENCIA, o KEYCLOAK_CLIENT_ID si no se define) y registra las políticas del Área 3 (design decisión 4).
/// PROGRAMAS_KEYCLOAK_ISSUER (opcional) es el emisor público con el que el navegador obtiene el token cuando difiere
/// de KEYCLOAK_URL (en Docker Compose: localhost:8080 frente a keycloak:8080); se aceptan ambos emisores del realm.
/// Copiado de Ascenso.Evaluacion.Api/Seguridad. No hay otra forma de autenticarse: sin token válido, 401.
/// </summary>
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

        // En Compose el contenedor consulta Keycloak por la red interna (http://keycloak:8080), pero el navegador
        // obtiene el token con el emisor público (http://localhost:8080). Se aceptan ambos emisores exactos;
        // la firma, la audiencia y el vencimiento se siguen validando contra el JWKS de Authority.
        var emisorInterno = $"{url}/realms/{realm}";
        var emisorPublico = (configuracion["PROGRAMAS_KEYCLOAK_ISSUER"] ?? configuracion["KEYCLOAK_ISSUER"])?.TrimEnd('/');

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(opciones =>
            {
                opciones.Authority = $"{url}/realms/{realm}";
                opciones.Audience = audiencia;
                opciones.RequireHttpsMetadata = url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                opciones.MapInboundClaims = false; // conservar "sub" y "amr" tal como vienen
                var emisorPublico = configuracion["PROGRAMAS_KEYCLOAK_ISSUER"]?.TrimEnd('/');
                if (!string.IsNullOrWhiteSpace(emisorPublico))
                    // Las pantallas traen el emisor público; las cuentas de servicio, el interno de KEYCLOAK_URL.
                    opciones.TokenValidationParameters.ValidIssuers = [$"{url}/realms/{realm}", emisorPublico];
                opciones.TokenValidationParameters.NameClaimType = ClaimsDeAscenso.Sujeto;
                opciones.TokenValidationParameters.RoleClaimType = ClaimTypes.Role;
                opciones.Events = new JwtBearerEvents { OnTokenValidated = AgregarRolesDelRealm };
            });

        services.AddAuthorization(autorizacion =>
        {
            // Seguro por defecto: toda ruta sin [Authorize] explícito exige un usuario autenticado
            // (solo /salud lo evita con AllowAnonymous).
            autorizacion.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();

            // HU-26 y HU-28: solo la Dirección, con verificación en dos pasos (RN-12).
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaDireccion, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(TiposDeUsuario.Direccion)
                .RequireAssertion(c => TieneSegundoFactor(c.User)));

            // HU-27: Coordinador con 2FA; que sea el responsable lo verifica AlcanceDelProgramaBehavior.
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaCoordinador, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(TiposDeUsuario.Coordinador)
                .RequireAssertion(c => TieneSegundoFactor(c.User)));

            // HU-28: personal interno que publica o supervisa ciclos (Coordinador o Dirección) con 2FA.
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaUsuarioInterno, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(TiposDeUsuario.Coordinador, TiposDeUsuario.Direccion)
                .RequireAssertion(c => TieneSegundoFactor(c.User)));

            // HU-29: donantes, aportes y ajustes; Administrador financiero o Dirección con 2FA (CA-29.6).
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaFinanzasODireccion, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(TiposDeUsuario.AdministradorFinanciero, TiposDeUsuario.Direccion)
                .RequireAssertion(c => TieneSegundoFactor(c.User)));

            // HU-30: convenios para el Área 1; rol de servicio, o Dirección o Coordinador con 2FA.
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaConveniosParaIntegracion, politica => politica
                .RequireAuthenticatedUser()
                .RequireAssertion(c =>
                    c.User.IsInRole(ClaimsDeAscenso.RolIntegracion)
                    || ((c.User.IsInRole(TiposDeUsuario.Direccion) || c.User.IsInRole(TiposDeUsuario.Coordinador))
                        && TieneSegundoFactor(c.User))));

            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaCondicionesParaCiclos, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolIntegracion));

            // HU-33: reservar y liberar lo piden otros servicios (HU-34, renovaciones del Área 5); nunca una persona.
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaReservasDePresupuesto, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolIntegracion));

            // HU-32/HU-33: cifras del programa; Dirección, Finanzas o Coordinador (responsable, lo verifica el alcance) con 2FA.
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaPresupuestoDelPrograma, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(TiposDeUsuario.Direccion, TiposDeUsuario.AdministradorFinanciero, TiposDeUsuario.Coordinador)
                .RequireAssertion(c => TieneSegundoFactor(c.User)));

            // HU-35: el postulante responde su oferta; la HU solo exige sesión iniciada.
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaPostulante, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(TiposDeUsuario.Postulante));

            // HU-37: el becario entrega su compromiso; la HU solo exige sesión iniciada.
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaBecario, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(TiposDeUsuario.Becario));

            // HU-37 (CA-37.3): ¿habilita desembolsos? Área 4 (servicio), o Finanzas o Dirección con 2FA.
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaDesembolsos, politica => politica
                .RequireAuthenticatedUser()
                .RequireAssertion(c =>
                    c.User.IsInRole(ClaimsDeAscenso.RolIntegracion)
                    || ((c.User.IsInRole(TiposDeUsuario.AdministradorFinanciero) || c.User.IsInRole(TiposDeUsuario.Direccion))
                        && TieneSegundoFactor(c.User))));

            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaBeneficiosParaPostular, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(ClaimsDeAscenso.RolIntegracion));

            // HU-39: historial de becas; Coordinador, Dirección o Finanzas con 2FA (el alcance lo aplica la política del dominio).
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaHistorial, politica => politica
                .RequireAuthenticatedUser()
                .RequireRole(TiposDeUsuario.Coordinador, TiposDeUsuario.Direccion, TiposDeUsuario.AdministradorFinanciero)
                .RequireAssertion(c => TieneSegundoFactor(c.User)));

            // Eventos de integración: rol de servicio, o Dirección con 2FA para pruebas manuales; nunca anónimo.
            autorizacion.AddPolicy(ClaimsDeAscenso.PoliticaIntegracionDeEventos, politica => politica
                .RequireAuthenticatedUser()
                .RequireAssertion(c =>
                    c.User.IsInRole(ClaimsDeAscenso.RolIntegracion)
                    || (c.User.IsInRole(TiposDeUsuario.Direccion) && TieneSegundoFactor(c.User))));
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
