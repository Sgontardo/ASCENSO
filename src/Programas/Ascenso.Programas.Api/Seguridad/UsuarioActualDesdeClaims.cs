using System.Security.Claims;
using Ascenso.Programas.Application.Abstractions;

namespace Ascenso.Programas.Api.Seguridad;

/// <summary>
/// El usuario actual sale del JWT de Keycloak de cada petición, nunca de valores fijos ni de encabezados propios
/// (HU-27 tarea 5.2; cambio técnico, design decisión 4).
/// <c>sub</c> → identificador; el rol del realm que sea un tipo de usuario del Área 3 → tipo de usuario
/// (Keycloak también envía roles por defecto, como <c>offline_access</c>); <c>amr</c> con <c>otp</c> → 2FA (RN-12).
/// </summary>
public sealed class UsuarioActualDesdeClaims : IUsuarioActual
{
    private readonly IHttpContextAccessor _accesor;

    public UsuarioActualDesdeClaims(IHttpContextAccessor accesor) => _accesor = accesor;

    private ClaimsPrincipal? Usuario => _accesor.HttpContext?.User;

    public Guid UsuarioId =>
        Guid.TryParse(Usuario?.FindFirst(ClaimsDeAscenso.Sujeto)?.Value, out var id) ? id : Guid.Empty;

    public string Rol =>
        Usuario?.FindAll(ClaimTypes.Role)
            .Select(c => c.Value)
            .FirstOrDefault(r => ClaimsDeAscenso.TiposDeUsuarioDelArea.Contains(r))
        ?? string.Empty;

    public bool Tiene2FA => Usuario is { } u && ConfiguracionDeSeguridad.TieneSegundoFactor(u);
}
