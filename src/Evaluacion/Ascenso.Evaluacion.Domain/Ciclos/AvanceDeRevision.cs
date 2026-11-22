using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Ciclos;

/// <summary>
/// Resumen del avance de revisión de una postulación En evaluación del ciclo (HU-19, CA-19.6, RD-71 a RD-73).
/// </summary>
public sealed record AvanceDePostulacion(
    PostulacionId PostulacionId,
    string Nombre,
    int Asignadas,
    int EnBorrador,
    int Enviadas,
    int Anuladas,
    IReadOnlyList<string> EvaluadoresPendientes,
    IReadOnlyList<UsuarioId> EvaluadoresConEnviada)
{
    public int Pendientes => Asignadas + EnBorrador;
    public bool SinEvaluaciones => Asignadas == 0 && EnBorrador == 0 && Enviadas == 0 && Anuladas == 0;
    public int Validas => Pendientes + Enviadas;
}

/// <summary>
/// Value Object que agrega el avance de revisión de las postulaciones En evaluación del ciclo para evaluar
/// las reglas de cierre en <see cref="CicloDeEvaluacion.CerrarPeriodoDeRevision"/> (HU-19).
/// </summary>
public sealed record AvanceDeRevision(IReadOnlyList<AvanceDePostulacion> Postulaciones)
{
    public static readonly AvanceDeRevision Vacio = new(Array.Empty<AvanceDePostulacion>());

    public int Pendientes => Postulaciones.Sum(p => p.Pendientes);

    public AvanceDePostulacion? Postulacion(PostulacionId postulacionId) =>
        Postulaciones.FirstOrDefault(p => p.PostulacionId == postulacionId);
}
