using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Ciclos;

/// <summary>Errores esperados del negocio del ciclo de evaluación (D-A2-02).</summary>
public static class CicloErrors
{
    /// <summary>
    /// El ciclo de postulación no existe o no es del programa indicado (HU-15 precondiciones, RD-46).
    /// No distingue los dos casos para no revelar ciclos de otros programas.
    /// </summary>
    public static readonly Error NoEncontrado = new(
        "Ciclo.NoEncontrado",
        "No se encontró el ciclo de postulación en este programa.");

    /// <summary>RD-41: no se inicia la evaluación sin una rúbrica Vigente.</summary>
    public static readonly Error RubricaNoVigente = new(
        "Ciclo.RubricaNoVigente",
        "El ciclo necesita una rúbrica Vigente para asignar evaluadores.");
}
