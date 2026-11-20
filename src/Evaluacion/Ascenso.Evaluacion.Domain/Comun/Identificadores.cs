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
