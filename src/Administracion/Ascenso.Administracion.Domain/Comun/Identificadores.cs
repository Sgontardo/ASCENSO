namespace Ascenso.Administracion.Domain.Comun;

// Identificadores tipados: el compilador impide mezclar ids de distintas cosas.

/// <summary>Usuario de la plataforma (el "sub" del JWT de Keycloak).</summary>
public readonly record struct UsuarioId(Guid Valor)
{
    public static UsuarioId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

/// <summary>Periodo académico. Otras áreas lo referencian por este id o por su código AAAA-N.</summary>
public readonly record struct PeriodoId(Guid Valor)
{
    public static PeriodoId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

/// <summary>Conflicto de interés declarado (HU-79).</summary>
public readonly record struct ConflictoId(Guid Valor)
{
    public static ConflictoId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

/// <summary>
/// Persona postulante (Área 1). El conflicto se liga a la persona, no a una postulación, para que siga vigente en
/// los ciclos siguientes (CA-79.5).
/// </summary>
public readonly record struct PersonaId(Guid Valor)
{
    public override string ToString() => Valor.ToString();
}

/// <summary>Reasignación de las decisiones sobre un postulante a un responsable alterno (HU-79).</summary>
public readonly record struct ResponsableAlternoId(Guid Valor)
{
    public static ResponsableAlternoId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

public readonly record struct CodigoDeVerificacionId(Guid Valor)
{
    public static CodigoDeVerificacionId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

/// <summary>Acceso denegado registrado (HU-77).</summary>
public readonly record struct AccesoDenegadoId(Guid Valor)
{
    public static AccesoDenegadoId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}
