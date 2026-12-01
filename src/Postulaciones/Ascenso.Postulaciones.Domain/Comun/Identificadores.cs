namespace Ascenso.Postulaciones.Domain.Comun;

public readonly record struct PostulanteId(Guid Valor)
{
    public static PostulanteId Nuevo() => new(Guid.NewGuid());
    public static PostulanteId Desde(Guid valor) => new(valor);
    public override string ToString() => Valor.ToString();
}

public readonly record struct CuentaId(string Valor)
{
    public static Result<CuentaId> Crear(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
            return Error.Validacion("Cuenta.Requerida", "El identificador de cuenta es obligatorio.");

        return new CuentaId(valor.Trim());
    }

    public override string ToString() => Valor;
}

public readonly record struct ProgramaId(Guid Valor);
public readonly record struct UniversidadId(Guid Valor);
public readonly record struct CarreraId(Guid Valor);
