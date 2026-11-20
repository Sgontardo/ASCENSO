namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>
/// Evaluaciones de una postulación frente a su mínimo (HU-16 paso 3, FA-3). Una postulación
/// "Requiere reasignación" si tiene al menos una Anulada y menos válidas que su mínimo (RD-54).
/// </summary>
public sealed record SituacionDeLaPostulacion(int Validas, int Anuladas, int Minimo)
{
    public bool RequiereReasignacion => Anuladas > 0 && Validas < Minimo;
}
