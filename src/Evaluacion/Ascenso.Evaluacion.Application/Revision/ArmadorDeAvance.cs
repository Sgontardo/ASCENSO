using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;

namespace Ascenso.Evaluacion.Application.Revision;

/// <summary>
/// Construye el <see cref="AvanceDeRevision"/> y las proyecciones de evaluaciones del comité resolviendo nombres
/// de evaluadores desde el comité y nombres de criterios desde la rúbrica (HU-19, RD-71, RD-75, RD-76).
/// </summary>
internal static class ArmadorDeAvance
{
    public const string EvaluadorSinNombre = "Evaluador sin nombre";
    public const string CriterioSinNombre = "Criterio desconocido";

    public static IReadOnlyDictionary<UsuarioId, string> NombresDeEvaluadores(ComiteEvaluador? comite) =>
        comite is null
            ? new Dictionary<UsuarioId, string>()
            : comite.Miembros.ToDictionary(m => m.UsuarioId, m => m.Nombre);

    public static IReadOnlyDictionary<CriterioId, string> NombresDeCriterios(CicloDeEvaluacion? ciclo) =>
        ciclo is null
            ? new Dictionary<CriterioId, string>()
            : ciclo.Rubrica.Criterios.ToDictionary(c => c.Id, c => c.Nombre);

    public static string NombreDelEvaluador(IReadOnlyDictionary<UsuarioId, string> nombres, UsuarioId evaluadorId) =>
        nombres.TryGetValue(evaluadorId, out var nombre) ? nombre : EvaluadorSinNombre;

    public static AvanceDeRevision Construir(
        IReadOnlyList<PostulacionEnEvaluacion> postulacionesEnEvaluacion,
        IReadOnlyList<EvaluacionEnRevision> evaluacionesDelCiclo,
        ComiteEvaluador? comite)
    {
        var nombres = NombresDeEvaluadores(comite);
        var porPostulacion = evaluacionesDelCiclo.ToLookup(e => e.PostulacionId);

        var avances = new List<AvanceDePostulacion>(postulacionesEnEvaluacion.Count);
        foreach (var postulacion in postulacionesEnEvaluacion)
        {
            var evals = porPostulacion[postulacion.PostulacionId].ToList();
            var asignadas = evals.Count(e => e.Estado == EstadoEvaluacion.Asignada);
            var enBorrador = evals.Count(e => e.Estado == EstadoEvaluacion.EnBorrador);
            var enviadas = evals.Count(e => e.Estado == EstadoEvaluacion.Enviada);
            var anuladas = evals.Count(e => e.Estado == EstadoEvaluacion.Anulada);

            var pendientes = evals
                .Where(e => e.Estado is EstadoEvaluacion.Asignada or EstadoEvaluacion.EnBorrador)
                .Select(e => NombreDelEvaluador(nombres, e.EvaluadorId))
                .ToList();

            var conEnviada = evals
                .Where(e => e.Estado == EstadoEvaluacion.Enviada)
                .Select(e => e.EvaluadorId)
                .Distinct()
                .ToList();

            avances.Add(new AvanceDePostulacion(
                postulacion.PostulacionId,
                postulacion.NombreDelPostulante,
                asignadas,
                enBorrador,
                enviadas,
                anuladas,
                pendientes,
                conEnviada));
        }

        return new AvanceDeRevision(avances);
    }

    public static EvaluacionDelComiteDto MapearEvaluacion(
        EvaluacionEnRevision evaluacion,
        IReadOnlyDictionary<UsuarioId, string> nombresEvaluadores,
        IReadOnlyDictionary<CriterioId, string> nombresCriterios,
        bool esPropia = false)
    {
        var notas = evaluacion.Notas
            .Select(n => new NotaConCriterioDto(
                nombresCriterios.TryGetValue(n.CriterioId, out var nombreCriterio) ? nombreCriterio : CriterioSinNombre,
                n.Puntuacion,
                n.Comentario))
            .ToList();

        return new EvaluacionDelComiteDto(
            NombreDelEvaluador(nombresEvaluadores, evaluacion.EvaluadorId),
            evaluacion.Puntaje,
            notas,
            esPropia);
    }
}
