using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;

namespace Ascenso.Evaluacion.Domain.Visibilidad;

/// <summary>
/// Política de visibilidad de puntuaciones cruzadas entre evaluadores y del Coordinador (RN-08, HU-19 CA-19.3,
/// CA-19.4, CA-19.6, RD-75, RD-76). Servicio de dominio puro sin repositorios (D-A2-07).
/// </summary>
public sealed class PoliticaDeVisibilidad
{
    /// <summary>
    /// Permite ver las puntuaciones del comité de una postulación solo con el periodo cerrado y cuando la
    /// evaluación propia del evaluador está Enviada (no Anulada). Una evaluación adicional (HU-22 CA-22.5) nunca
    /// obtiene puntuaciones previas, ni siquiera después de enviar.
    /// </summary>
    public Result PuedeVerPuntuacionesCruzadas(PeriodoDeRevision periodo, Evaluaciones.Evaluacion propia)
    {
        if (propia.EsAdicional)
            return EvaluacionErrors.PuntuacionesAccesoDenegado;

        if (!periodo.EstaCerrado)
            return EvaluacionErrors.RevisionAbierta;

        if (propia.Estado != EstadoEvaluacion.Enviada)
            return EvaluacionErrors.PuntuacionesAccesoDenegado;

        return Result.Exito();
    }

    /// <summary>El Coordinador ve puntuaciones, comentarios y puntajes solo tras cerrar la revisión (CA-19.6, RD-76).</summary>
    public bool CoordinadorPuedeVerPuntuaciones(PeriodoDeRevision periodo) => periodo.EstaCerrado;
}
