using System.Security.Claims;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Microsoft.AspNetCore.Authorization;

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

    public string Rol
    {
        get
        {
            var usuario = Usuario;
            if (usuario is null) return string.Empty;
            // Keycloak conserva Postulante al habilitar Becario. El orden del JWT no define el rol de la operación.
            if (usuario.IsInRole(TiposDeUsuario.Postulante) && usuario.IsInRole(TiposDeUsuario.Becario))
            {
                var politica = _accesor.HttpContext?.GetEndpoint()?.Metadata.GetMetadata<IAuthorizeData>()?.Policy;
                if (politica == ClaimsDeAscenso.PoliticaPostulante) return TiposDeUsuario.Postulante;
                if (politica == ClaimsDeAscenso.PoliticaBecario) return TiposDeUsuario.Becario;
            }
            return usuario.FindAll(ClaimTypes.Role).Select(c => c.Value)
                .FirstOrDefault(ClaimsDeAscenso.TiposDeUsuarioDelArea.Contains) ?? string.Empty;
        }
    }

    public bool Tiene2FA => Usuario is { } u && ConfiguracionDeSeguridad.TieneSegundoFactor(u);
}
