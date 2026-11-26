using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>
/// Especificación de dominio de HU-22 (RD-93): existe una evaluación adicional vigente para la postulación cuando
/// alguna adicional está Asignada o En borrador y su fecha límite propia todavía no llegó. Se evalúa únicamente con
/// <c>FechaLimiteAdicional.Valor &gt; ahora</c>, nunca con <see cref="Evaluacion.VencimientoNotificadoEn"/>, para que
/// una adicional vencida habilite de inmediato otra solicitud o la decisión justificada sin esperar a Hangfire.
/// Recibe las evaluaciones ya cargadas: no usa repositorios.
/// </summary>
public sealed class EvaluacionAdicionalVigente
{
    public bool SeCumpleEn(IReadOnlyCollection<Evaluacion> evaluacionesDeLaPostulacion, DateTimeOffset ahora) =>
        VigenteEn(evaluacionesDeLaPostulacion, ahora) is not null;

    /// <summary>La adicional vigente de menor fecha límite, o null si no hay ninguna (RD-93).</summary>
    public Evaluacion? VigenteEn(IReadOnlyCollection<Evaluacion> evaluacionesDeLaPostulacion, DateTimeOffset ahora) =>
        evaluacionesDeLaPostulacion
            .Where(e =>
                e.EsAdicional
                && e.Estado is EstadoEvaluacion.Asignada or EstadoEvaluacion.EnBorrador
                && e.FechaLimiteAdicional is { } fechaLimite
                && fechaLimite.EstaVigente(ahora))
            .OrderBy(e => e.FechaLimiteAdicional!.Valor)
            .FirstOrDefault();
}
