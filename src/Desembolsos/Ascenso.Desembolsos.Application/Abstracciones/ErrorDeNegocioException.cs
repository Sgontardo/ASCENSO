using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Application.Abstracciones;

/// <summary>
/// Error esperado de negocio detectado al guardar (p. ej. violación de unicidad). Lo captura
/// TransaccionBehavior, revierte y lo devuelve como Result de fallo.
/// </summary>
public sealed class ErrorDeNegocioException : Exception
{
    public ErrorDeNegocioException(Error error) : base(error.ToString()) => Error = error;

    public Error Error { get; }
}
