namespace Ascenso.Desembolsos.Domain.Comun;

file static class ValidacionDeGuid
{
    public static Guid NoVacio(Guid valor, string paramName) =>
        valor == Guid.Empty
            ? throw new ArgumentException("El identificador no puede ser vacío.", paramName)
            : valor;
}

/// <summary>Identificador tipado del becario titular de los datos de pago.</summary>
public readonly record struct BecarioId
{
    public Guid Valor { get; }

    public BecarioId(Guid valor) => Valor = ValidacionDeGuid.NoVacio(valor, nameof(valor));

    public static BecarioId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

/// <summary>Identificador tipado de la beca consultada en Seguimiento.</summary>
public readonly record struct BecaId
{
    public Guid Valor { get; }

    public BecaId(Guid valor) => Valor = ValidacionDeGuid.NoVacio(valor, nameof(valor));

    public static BecaId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

/// <summary>Identificador tipado del usuario autenticado (Keycloak).</summary>
public readonly record struct UsuarioId
{
    public Guid Valor { get; }

    public UsuarioId(Guid valor) => Valor = ValidacionDeGuid.NoVacio(valor, nameof(valor));

    public static UsuarioId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

/// <summary>Identificador tipado del calendario de desembolsos de una beca y periodo.</summary>
public readonly record struct CalendarioId
{
    public Guid Valor { get; }

    public CalendarioId(Guid valor) => Valor = ValidacionDeGuid.NoVacio(valor, nameof(valor));

    public static CalendarioId Nuevo() => new(Guid.NewGuid());
    public override string ToString() => Valor.ToString();
}

/// <summary>Identificador tipado de un desembolso dentro del calendario.</summary>
public readonly record struct DesembolsoId
{
    public Guid Valor { get; }

    public DesembolsoId(Guid valor) => Valor = ValidacionDeGuid.NoVacio(valor, nameof(valor));

    public static DesembolsoId Nuevo() => new(Guid.NewGuid());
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
