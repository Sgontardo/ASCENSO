namespace Ascenso.Programas.Application.Abstractions;

/// <summary>
/// HU-29: dos altas simultáneas con la misma identificación fiscal; el índice único de la base rechazó la segunda.
/// Infraestructura la lanza al detectar la violación y <c>TransaccionBehavior</c> la traduce en
/// <c>Donante.IdentificacionDuplicada</c> (design HU-29, decisión 7).
/// </summary>
public sealed class IdentificacionDuplicadaException : Exception
{
    public IdentificacionDuplicadaException(string mensaje, Exception? causa = null) : base(mensaje, causa) { }
}
