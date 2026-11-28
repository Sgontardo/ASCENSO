namespace Ascenso.Postulaciones.Domain.Comun;

public class Result
{
    protected Result(bool esExitoso, Error error)
    {
        if (esExitoso && error != Error.Ninguno)
            throw new InvalidOperationException("Un resultado exitoso no puede tener error.");
        if (!esExitoso && error == Error.Ninguno)
            throw new InvalidOperationException("Un resultado fallido debe tener un error.");

        EsExitoso = esExitoso;
        Error = error;
    }

    public bool EsExitoso { get; }
    public bool EsFallido => !EsExitoso;
    public Error Error { get; }

    public static Result Exito() => new(true, Error.Ninguno);
    public static Result Fallo(Error error) => new(false, error);
    public static Result<T> Exito<T>(T valor) => new(valor, true, Error.Ninguno);
    public static Result<T> Fallo<T>(Error error) => new(default, false, error);
}

public sealed class Result<T> : Result
{
    private readonly T? _valor;

    internal Result(T? valor, bool esExitoso, Error error) : base(esExitoso, error)
    {
        _valor = valor;
    }

    public T Valor => EsExitoso
        ? _valor!
        : throw new InvalidOperationException("No se puede acceder al valor de un resultado fallido.");

    public static implicit operator Result<T>(T valor) => Exito(valor);
    public static implicit operator Result<T>(Error error) => Fallo<T>(error);
}
