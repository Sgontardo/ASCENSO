namespace Ascenso.Programas.Application.Abstractions;

/// <summary>
/// Abstracción del reloj del sistema para permitir fechas deterministas en pruebas (2.1.5).
/// </summary>
public interface IReloj
{
    DateTimeOffset Ahora { get; }
}
