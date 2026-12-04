using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Enum con los estados del ciclo de vida de un programa de becas.
/// Los nombres respetan el lenguaje ubicuo del documento oficial (CLAUDE.md).
/// </summary>
public enum EstadoPrograma
{
    EnConfiguracion = 1,
    PendienteDeAprobacion = 2,
    Vigente = 3
}
