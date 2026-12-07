namespace Ascenso.GestionDeBecas.Domain.Comun;

file static class ValidacionDeGuid
{
    public static Guid NoVacio(Guid valor, string paramName) =>
        valor == Guid.Empty
            ? throw new ArgumentException("El identificador no puede ser vacío.", paramName)
            : valor;
}

/// <summary>Identificador tipado de la beca. Es el mismo <c>becaId</c> que emite Programas en <c>OfertaAceptada</c>.</summary>
public readonly record struct BecaId
{
    public Guid Valor { get; }

    public BecaId(Guid valor) => Valor = ValidacionDeGuid.NoVacio(valor, nameof(valor));

    public static BecaId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

/// <summary>Identificador tipado del becario titular de la beca.</summary>
public readonly record struct BecarioId
{
    public Guid Valor { get; }

    public BecarioId(Guid valor) => Valor = ValidacionDeGuid.NoVacio(valor, nameof(valor));

    public static BecarioId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

/// <summary>
/// Identificador tipado de la persona. En Programas equivale a <c>PostulanteId</c>
/// (se usa <c>personaId</c> si llega explícito y <c>postulanteId</c> como respaldo).
/// </summary>
public readonly record struct PersonaId
{
    public Guid Valor { get; }

    public PersonaId(Guid valor) => Valor = ValidacionDeGuid.NoVacio(valor, nameof(valor));

    public static PersonaId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

/// <summary>Identificador tipado del programa de beca (Área 3).</summary>
public readonly record struct ProgramaId
{
    public Guid Valor { get; }

    public ProgramaId(Guid valor) => Valor = ValidacionDeGuid.NoVacio(valor, nameof(valor));

    public static ProgramaId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

/// <summary>Identificador tipado de la oferta aceptada que origina la beca (INV-BEC-13).</summary>
public readonly record struct OfertaId
{
    public Guid Valor { get; }

    public OfertaId(Guid valor) => Valor = ValidacionDeGuid.NoVacio(valor, nameof(valor));

    public static OfertaId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

/// <summary>Identificador tipado de la universidad aliada (Área 3).</summary>
public readonly record struct UniversidadId
{
    public Guid Valor { get; }

    public UniversidadId(Guid valor) => Valor = ValidacionDeGuid.NoVacio(valor, nameof(valor));

    public static UniversidadId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}
