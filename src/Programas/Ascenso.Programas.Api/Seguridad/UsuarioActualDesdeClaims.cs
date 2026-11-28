using System.Security.Claims;
using Ascenso.Programas.Application.Abstractions;

namespace Ascenso.Programas.Api.Seguridad;

/// <summary>
/// HU-27 (tarea 5.2): el usuario actual sale del JWT de cada petición, nunca de valores fijos.
/// <c>sub</c> (o NameIdentifier) → identificador; <c>role</c> → tipo de usuario; <c>2fa=true</c> o
/// <c>amr</c> con <c>otp</c> (lo que emite Keycloak) → verificación en dos pasos (RN-12).
/// </summary>
public sealed class UsuarioActualDesdeClaims : IUsuarioActual
{
    private readonly IHttpContextAccessor _accesor;

    public UsuarioActualDesdeClaims(IHttpContextAccessor accesor) => _accesor = accesor;

    private ClaimsPrincipal? Usuario => _accesor.HttpContext?.User;

    public Guid UsuarioId
    {
        get
        {
            var valor = Usuario?.FindFirst("sub")?.Value ?? Usuario?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(valor, out var id) ? id : Guid.Empty;
        }
    }

    public string Rol => Usuario?.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;

    public bool Tiene2FA =>
        Usuario is { } u &&
        (string.Equals(u.FindFirst("2fa")?.Value, "true", StringComparison.OrdinalIgnoreCase) ||
         u.FindAll("amr").Any(c => string.Equals(c.Value, "otp", StringComparison.OrdinalIgnoreCase)));
}
