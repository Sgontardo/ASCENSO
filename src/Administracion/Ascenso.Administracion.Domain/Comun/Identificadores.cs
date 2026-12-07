namespace Ascenso.Administracion.Domain.Comun;

// Identificadores tipados: el compilador impide mezclar ids de distintas cosas.

/// <summary>Usuario de la plataforma (el "sub" del JWT de Keycloak).</summary>
public readonly record struct UsuarioId(Guid Valor)
{
    public static UsuarioId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

