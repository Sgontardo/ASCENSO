namespace Ascenso.Comunicaciones.Domain.Comun;

// Identificadores tipados: el compilador impide mezclar ids de distintas cosas.

/// <summary>Usuario de la plataforma (el "sub" del JWT de Keycloak).</summary>
public readonly record struct UsuarioId(Guid Valor)
{
    public static UsuarioId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

/// <summary>Notificación de un hito (HU-62).</summary>
public readonly record struct NotificacionId(Guid Valor)
{
    public static NotificacionId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

public readonly record struct PlazoId(Guid Valor)
{
    public static PlazoId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}
