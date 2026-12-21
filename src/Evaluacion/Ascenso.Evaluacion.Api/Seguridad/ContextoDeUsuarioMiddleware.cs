using System.Security.Claims;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Infrastructure.Contexto;

namespace Ascenso.Evaluacion.Api.Seguridad;

/// <summary>
/// Traduce el JWT validado al contexto de ejecución de la solicitud (IUsuarioActual e ICorrelacion):
/// el dominio y la aplicación nunca ven el token. También propaga el id de correlación (X-Correlation-Id).
/// </summary>
public sealed class ContextoDeUsuarioMiddleware
{
    public const string CabeceraDeCorrelacion = "X-Correlation-Id";

    private readonly RequestDelegate _siguiente;

    public ContextoDeUsuarioMiddleware(RequestDelegate siguiente) => _siguiente = siguiente;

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
            var programas = usuario.FindAll(ClaimsDeAscenso.ProgramasACargo)
                .SelectMany(c => c.Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Select(v => Guid.TryParse(v, out var g) ? g : Guid.Empty)
                .Where(g => g != Guid.Empty)
                .Select(g => new ProgramaId(g));

            // El rol que queda en la bitácora: primero los del Área 2, luego PersonalInterno, luego el primero del token.
            var rol = usuario.IsInRole(ClaimsDeAscenso.RolCoordinador) ? ClaimsDeAscenso.RolCoordinador
                : usuario.IsInRole(ClaimsDeAscenso.RolMiembroDelComite) ? ClaimsDeAscenso.RolMiembroDelComite
                : usuario.IsInRole(ClaimsDeAscenso.RolPersonalInterno) ? ClaimsDeAscenso.RolPersonalInterno
                : usuario.FindFirstValue(ClaimTypes.Role) ?? "SinRol";

            contexto.EstablecerUsuario(
                new UsuarioId(id), rol, programas, ConfiguracionDeSeguridad.TieneSegundoFactor(usuario), correlacion);
        }
        else
        {
            contexto.EstablecerUsuario(default, "Anonimo", Array.Empty<ProgramaId>(), false, correlacion);
        }

        return _siguiente(http);
    }
}
