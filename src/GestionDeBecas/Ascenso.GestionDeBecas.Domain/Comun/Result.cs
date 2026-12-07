namespace Ascenso.GestionDeBecas.Domain.Comun;

/// <summary>
/// Resultado de una operación que puede fallar por una regla del negocio sin lanzar excepciones.
/// </summary>
public class Result
{
    protected Result(bool esExito, Error error)
    {
        if (esExito && error != Error.Ninguno)
            throw new InvalidOperationException("Un resultado exitoso no puede tener error.");
        if (!esExito && error == Error.Ninguno)
            throw new InvalidOperationException("Un resultado fallido debe tener un error.");

        EsExito = esExito;
        Error = error;
    }

    public bool EsExito { get; }
    public bool EsFallo => !EsExito;
    public Error Error { get; }

    public static Result Exito() => new(true, Error.Ninguno);
    public static Result Fallo(Error error) => new(false, error);

    public static Result<T> Exito<T>(T valor) => new(valor, true, Error.Ninguno);
    public static Result<T> Fallo<T>(Error error) => new(default!, false, error);

    public static implicit operator Result(Error error) => Fallo(error);
}

/// <summary>Resultado que, si es exitoso, lleva un valor de tipo <typeparamref name="T"/>.</summary>
public sealed class Result<T> : Result
{
    private readonly T _valor;

    internal Result(T valor, bool esExito, Error error) : base(esExito, error) => _valor = valor;

    /// <summary>Valor del resultado. Lanza si el resultado es un fallo.</summary>
    public T Valor => EsExito
        ? _valor
        : throw new InvalidOperationException($"Un resultado fallido no tiene valor. Error: {Error}");

    public static implicit operator Result<T>(T valor) => Exito(valor);
    public static implicit operator Result<T>(Error error) => Fallo<T>(error);
}
