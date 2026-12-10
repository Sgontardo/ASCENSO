using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>Lo que el Coordinador pide para una postulación del lote (HU-16 paso 4).</summary>
public sealed record SolicitudDeAsignacion(
    PostulacionId PostulacionId,
    PostulanteId PostulanteId,
    IReadOnlyList<UsuarioId> Elegidos,
    string? Justificacion);

/// <summary>Lo que el Coordinador pide como evaluación adicional de una postulación En discrepancia (HU-22 paso 2).</summary>
public sealed record SolicitudDeEvaluacionAdicional(
    PostulacionId PostulacionId,
    PostulanteId PostulanteId,
    UsuarioId EvaluadorId,
    DateTimeOffset FechaLimite);

/// <summary>
/// Servicio de dominio de la HU-16: la regla de asignación toca el comité, el ciclo y las evaluaciones de la
/// postulación, que son agregados distintos (12-servicios-fabricas-y-repositorios). Recibe todo ya cargado y
/// no usa repositorios. La consulta de evaluadores disponibles y el comando usan el mismo criterio, para que
/// lo que se ofrece y lo que el servidor acepta no diverjan (RD-51).
/// </summary>
public sealed class ServicioDeAsignacion
{
    /// <summary>
    /// Miembros activos del comité sin conflicto con el postulante en el ciclo (RN-02, RD-52) y sin una evaluación
    /// previa de la postulación, aunque esté Anulada (RD-50). Vacía → FA-4.
    /// </summary>
    public IReadOnlyList<MiembroDelComite> EvaluadoresDisponibles(
        ComiteEvaluador comite,
        IReadOnlyCollection<Evaluacion> evaluacionesDeLaPostulacion,
        IReadOnlySet<UsuarioId> conflictos)
    {
        var yaEvaluaron = YaEvaluaron(evaluacionesDeLaPostulacion);
        return comite.Miembros
            .Where(m => m.EstaActivo && !conflictos.Contains(m.UsuarioId) && !yaEvaluaron.Contains(m.UsuarioId))
            .ToList();
    }

    /// <summary>
    /// Crea las evaluaciones Asignadas de una postulación (HU-16 pasos 5 a 7). En orden:
    /// <list type="number">
    /// <item>la revisión del ciclo debe estar abierta (la abre <see cref="CicloDeEvaluacion.RegistrarAsignacion"/>);</item>
    /// <item>sin elegidos → <see cref="AsignacionErrors.SinEvaluadores"/>;</item>
    /// <item>se omiten los repetidos y quienes ya tuvieron una evaluación de la postulación (FA-6, RD-50);</item>
    /// <item>un elegido que no es miembro activo o tiene conflicto → <see cref="AsignacionErrors.EvaluadorNoDisponible"/> (RD-51);</item>
    /// <item>mínimo de válidas (RN-07, RD-07): si quedaría con una, exige la justificación y autoriza la
    /// excepción en el ciclo (FA-1, FA-2, RD-53); con ninguna → <see cref="AsignacionErrors.SinEvaluadores"/>.</item>
    /// </list>
    /// Si falla, no crea evaluaciones ni toca el ciclo.
    /// </summary>
    public Result<IReadOnlyList<Evaluacion>> Asignar(
        SolicitudDeAsignacion solicitud,
        ComiteEvaluador comite,
        CicloDeEvaluacion ciclo,
        IReadOnlyCollection<Evaluacion> evaluacionesDeLaPostulacion,
        IReadOnlySet<UsuarioId> conflictos,
        UsuarioId coordinadorId,
        DateTimeOffset ahora,
        Guid? loteId = null)
    {
        if (ciclo.Periodo.EstaCerrado)
            return CicloErrors.PeriodoDeRevisionCerrado;
        if (!ciclo.RevisionAbierta)
            return CicloErrors.RubricaNoVigente;

        if (solicitud.Elegidos.Count == 0)
            return AsignacionErrors.SinEvaluadores;

        var yaEvaluaron = YaEvaluaron(evaluacionesDeLaPostulacion);
        var nuevos = solicitud.Elegidos.Distinct().Where(e => !yaEvaluaron.Contains(e)).ToList();

        var noDisponible = nuevos.FirstOrDefault(e => !comite.EsMiembroActivo(e) || conflictos.Contains(e));
        if (noDisponible != default)
            return AsignacionErrors.EvaluadorNoDisponible(noDisponible);

        var validas = evaluacionesDeLaPostulacion.Count(e => e.EsValida) + nuevos.Count;
        if (validas == 0)
            return AsignacionErrors.SinEvaluadores;

        if (validas < ciclo.MinimoDeEvaluacionesPara(solicitud.PostulacionId))
        {
            // Solo puede faltar una: el mínimo es 2 sin excepción (RN-07, RD-53).
            var justificacion = Justificacion.Crear(solicitud.Justificacion);
            if (justificacion.EsFallo)
                return AsignacionErrors.JustificacionRequerida;

            var autorizada = ciclo.AutorizarEvaluadorUnico(
                solicitud.PostulacionId, justificacion.Valor, coordinadorId, ahora);
            if (autorizada.EsFallo)
                return autorizada.Error;
        }

        var fechaLimite = ciclo.Periodo.FechaLimite!;
        return nuevos
            .Select(evaluador => Evaluacion.Asignar(ciclo.Id, ciclo.ProgramaId, solicitud.PostulacionId,
                solicitud.PostulanteId, evaluador, fechaLimite, ahora, loteId))
            .ToList();
    }

    /// <summary>
    /// Crea la evaluación adicional solicitada por el Coordinador (HU-22 pasos 2 y 3, RD-91): exige una fecha límite
    /// futura y que el elegido esté entre los <see cref="EvaluadoresDisponibles"/> —activo, sin conflicto y sin
    /// ninguna evaluación previa de la postulación—. No exige el mínimo de HU-16, no abre ni altera el periodo de
    /// revisión y no registra la asignación en el ciclo. Si falla, no crea la evaluación.
    /// </summary>
    public Result<Evaluacion> AsignarAdicional(
        SolicitudDeEvaluacionAdicional solicitud,
        ComiteEvaluador comite,
        CicloDeEvaluacion ciclo,
        IReadOnlyCollection<Evaluacion> evaluacionesDeLaPostulacion,
        IReadOnlySet<UsuarioId> conflictos,
        DateTimeOffset ahora)
    {
        var fechaLimite = FechaLimite.Crear(solicitud.FechaLimite, ahora);
        if (fechaLimite.EsFallo)
            return fechaLimite.Error;

        var disponibles = EvaluadoresDisponibles(comite, evaluacionesDeLaPostulacion, conflictos);
        if (disponibles.All(m => m.UsuarioId != solicitud.EvaluadorId))
            return AsignacionErrors.EvaluadorNoDisponible(solicitud.EvaluadorId);

        return Evaluacion.AsignarAdicional(ciclo.Id, ciclo.ProgramaId, solicitud.PostulacionId,
            solicitud.PostulanteId, solicitud.EvaluadorId, fechaLimite.Valor, ahora);
    }

    private static HashSet<UsuarioId> YaEvaluaron(IEnumerable<Evaluacion> evaluacionesDeLaPostulacion) =>
        evaluacionesDeLaPostulacion.Select(e => e.EvaluadorId).ToHashSet();
}
