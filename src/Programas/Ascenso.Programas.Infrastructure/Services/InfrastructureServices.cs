using Ascenso.Programas.Application.Abstractions;

namespace Ascenso.Programas.Infrastructure.Services;

public sealed class SystemReloj : IReloj
{
    public DateTimeOffset Ahora => DateTimeOffset.UtcNow;
}

public sealed class UsuarioActualContext : IUsuarioActual
{
    public Guid UsuarioId { get; set; }
    public string Rol { get; set; } = string.Empty;
    public bool Tiene2FA { get; set; }
}
