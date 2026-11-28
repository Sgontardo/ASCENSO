namespace Ascenso.Programas.Domain.Shared;

/// <summary>
/// Encapsula el resultado de una operación que puede fallar con un <see cref="Error"/> de dominio,
/// evitando el uso de excepciones para flujos de control esperados.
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

    // Interoperabilidad con nombre inglés para seguir el diseño del spec
    public static Result Success() => Exito();
    public static Result Failure(Error error) => Fallo(error);
    public static Result<T> Success<T>(T valor) => Exito(valor);
    public static Result<T> Failure<T>(Error error) => Fallo<T>(error);
}

/// <summary>Resultado tipado que además porta un <typeparamref name="T"/> en caso de éxito.</summary>
public sealed class Result<T> : Result
{
    private readonly T _valor;

    internal Result(T valor, bool esExito, Error error) : base(esExito, error)
    {
        _valor = valor;
    }

    /// <summary>Valor resultado. Lanza si el resultado es un fallo.</summary>
    public T Valor => EsExito
        ? _valor
        : throw new InvalidOperationException($"No hay valor en un resultado fallido. Error: {Error}");

    public static implicit operator Result<T>(T valor) => Exito(valor);
}
