using System.Security.Claims;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Infrastructure.Contexto;

namespace Ascenso.Reporteria.Api.Seguridad;

/// <summary>
/// Traduce el JWT validado al contexto de ejecución de la solicitud (IUsuarioActual e ICorrelacion): el dominio
/// y la aplicación nunca ven el token. También propaga el id de correlación (X-Correlation-Id).
/// </summary>
public sealed class ContextoDeUsuarioMiddleware
{
    public const string CabeceraDeCorrelacion = "X-Correlation-Id";

    private static readonly string[] RolesConocidos =
    {
        ClaimsDeAscenso.RolDireccion, ClaimsDeAscenso.RolCoordinador, ClaimsDeAscenso.RolAdministradorFinanciero,
        ClaimsDeAscenso.RolMiembroDelComite
    };

    private readonly RequestDelegate _siguiente;

    public ContextoDeUsuarioMiddleware(RequestDelegate siguiente) => _siguiente = siguiente;

    /// <summary>El rol principal del JWT (también lo usa el hub del panel, que no pasa por este middleware).</summary>
    public static string RolDe(ClaimsPrincipal usuario) =>
        RolesConocidos.FirstOrDefault(usuario.IsInRole) ?? usuario.FindFirstValue(ClaimTypes.Role) ?? "SinRol";

    public Task InvokeAsync(HttpContext http, ContextoDeEjecucion contexto)
    {
        var correlacion = http.Request.Headers[CabeceraDeCorrelacion].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlacion) || correlacion.Length > 100)
            correlacion = http.TraceIdentifier;
        http.Response.Headers[CabeceraDeCorrelacion] = correlacion;

        var usuario = http.User;
        if (usuario.Identity?.IsAuthenticated == true &&
            Guid.TryParse(usuario.FindFirstValue(ClaimsDeAscenso.Sujeto), out var id))
        {
            var rol = RolDe(usuario);
            contexto.EstablecerUsuario(
                new UsuarioId(id), rol, ConfiguracionDeSeguridad.TieneSegundoFactor(usuario), correlacion);
            if (Guid.TryParse(usuario.FindFirstValue(ClaimsDeAscenso.BecarioId), out var becario) && becario != Guid.Empty)
                contexto.EstablecerBecario(becario);
            contexto.EstablecerAutorizacion(http.Request.Headers.Authorization.FirstOrDefault());
        }
        else
        {
            contexto.EstablecerUsuario(default, "Anonimo", false, correlacion);
        }

        return _siguiente(http);
    }
}
