using Ascenso.Programas.Application.Abstractions;

namespace Ascenso.Programas.Infrastructure.Services;

public sealed class SystemReloj : IReloj
{
    public DateTimeOffset Ahora => DateTimeOffset.UtcNow;
}

public sealed class UsuarioActualContext : IUsuarioActual
{
    public Guid UsuarioId { get; set; } = Guid.NewGuid();
    public string Rol { get; set; } = "Direccion";
    public bool Tiene2FA { get; set; } = true;
}
