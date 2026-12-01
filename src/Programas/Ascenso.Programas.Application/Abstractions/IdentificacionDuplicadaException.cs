using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Application.Abstractions;

/// <summary>
/// Dos altas simultáneas con la misma identificación; el índice único de la base rechazó la segunda.
/// Infraestructura la lanza al detectar la violación y <c>TransaccionBehavior</c> la traduce en el error de dominio
/// que trae (<see cref="Error"/>): <c>Donante.IdentificacionDuplicada</c> (HU-29) o
/// <c>Universidad.IdentificacionDuplicada</c> (HU-30). Sin error, se asume el de donantes (comportamiento de la HU-29).
/// </summary>
public sealed class IdentificacionDuplicadaException : Exception
{
    public IdentificacionDuplicadaException(string mensaje, Exception? causa = null, Error? error = null) : base(mensaje, causa)
        => Error = error;

    public Error? Error { get; }
}
