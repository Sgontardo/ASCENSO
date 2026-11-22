namespace Ascenso.Evaluacion.Domain.Comun;

// Identificadores tipados: el compilador impide mezclar, por ejemplo, un PostulacionId con un EvaluacionId.

public readonly record struct ProgramaId(Guid Valor)
{
    public static ProgramaId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

public readonly record struct UsuarioId(Guid Valor)
{
    public static UsuarioId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

public readonly record struct CicloId(Guid Valor)
{
    public static CicloId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

public readonly record struct PostulacionId(Guid Valor)
{
    public static PostulacionId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

/// <summary>Persona que presentó la postulación (Área 1). Se usa para excluir evaluadores con conflicto (RD-52).</summary>
public readonly record struct PostulanteId(Guid Valor)
{
    public static PostulanteId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

public readonly record struct EvaluacionId(Guid Valor)
{
    public static EvaluacionId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

public readonly record struct CriterioId(Guid Valor)
{
    public static CriterioId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

public readonly record struct CasoLimiteId(Guid Valor)
{
    public static CasoLimiteId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}
