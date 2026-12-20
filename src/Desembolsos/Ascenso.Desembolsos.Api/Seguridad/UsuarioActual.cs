using System.Security.Claims;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Api.Seguridad;

/// <summary>Identidad de la petición, leída del JWT. Nunca lanza: el 401 lo resuelve la autenticación.</summary>
public sealed class UsuarioActual : IUsuarioActual
{
    private readonly IHttpContextAccessor _http;

    public UsuarioActual(IHttpContextAccessor http) => _http = http;

    private ClaimsPrincipal Usuario => _http.HttpContext?.User ?? new ClaimsPrincipal(new ClaimsIdentity());

    public UsuarioId UsuarioId =>
        Guid.TryParse(Usuario.FindFirstValue(ClaimsDeAscenso.Sujeto), out var id) && id != Guid.Empty
            ? new UsuarioId(id)
            : default;

    public string Rol =>
        Usuario.IsInRole(ClaimsDeAscenso.RolBecario) ? ClaimsDeAscenso.RolBecario
        : Usuario.IsInRole(ClaimsDeAscenso.RolAdministradorFinanciero) ? ClaimsDeAscenso.RolAdministradorFinanciero
        : Usuario.IsInRole("Direccion") ? "Direccion"
        : Usuario.IsInRole("Coordinador") ? "Coordinador"
        : Usuario.IsInRole(ClaimsDeAscenso.RolIntegracion) ? ClaimsDeAscenso.RolIntegracion
        : Usuario.FindFirstValue(ClaimTypes.Role)
          ?? (Usuario.Identity?.IsAuthenticated == true ? "SinRol" : "Anonimo");

    public BecarioId? BecarioId =>
        Guid.TryParse(Usuario.FindFirstValue(ClaimsDeAscenso.BecarioId), out var id) && id != Guid.Empty
            ? new BecarioId(id)
            : null;

    public string Identificacion => Usuario.FindFirstValue(ClaimsDeAscenso.Identificacion) ?? string.Empty;

    public bool Tiene2FA => ConfiguracionDeSeguridad.TieneSegundoFactor(Usuario);

    public bool TieneRol(string rol) => Usuario.IsInRole(rol);
}
