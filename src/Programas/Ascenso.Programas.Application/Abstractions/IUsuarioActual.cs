namespace Ascenso.Programas.Application.Abstractions;

/// <summary>
/// Provee información del usuario autenticado en la solicitud actual (RN-12).
/// </summary>
public interface IUsuarioActual
{
    Guid UsuarioId { get; }
    string Rol { get; }
    bool Tiene2FA { get; }
}
