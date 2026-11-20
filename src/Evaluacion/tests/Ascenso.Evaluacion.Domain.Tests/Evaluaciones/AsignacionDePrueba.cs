using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Tests.Ciclos;

namespace Ascenso.Evaluacion.Domain.Tests.Evaluaciones;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>Escenario de la asignación (HU-16): ciclo con revisión abierta, comité de tres activos y una postulación.</summary>
internal sealed class AsignacionDePrueba
{
    public static readonly DateTimeOffset Ahora = CicloDePrueba.Ahora;

    public AsignacionDePrueba()
    {
        Ciclo = CicloDePrueba.ConRubricaCongelada();
        Comite = ComiteEvaluador.Conformar(Ciclo.ProgramaId);
        foreach (var miembro in new[] { Ana, Luis, Marta })
            Comite.AgregarMiembro(miembro, Ahora);
        Comite.LimpiarEventos();
    }

    public MiembroCandidato Ana { get; } = new(UsuarioId.Nuevo(), "Ana Pérez", TipoDeMiembro.Interno);
    public MiembroCandidato Luis { get; } = new(UsuarioId.Nuevo(), "Luis Gómez", TipoDeMiembro.Externo);
    public MiembroCandidato Marta { get; } = new(UsuarioId.Nuevo(), "Marta Ruiz", TipoDeMiembro.Interno);

    public CicloDeEvaluacion Ciclo { get; }
    public ComiteEvaluador Comite { get; }
    public PostulacionId Postulacion { get; } = PostulacionId.Nuevo();
    public PostulanteId Postulante { get; } = PostulanteId.Nuevo();
    public UsuarioId Coordinador { get; } = UsuarioId.Nuevo();

    public List<Evaluacion> Existentes { get; } = new();
    public HashSet<UsuarioId> Conflictos { get; } = new();

    public ServicioDeAsignacion Servicio { get; } = new();

    public Result<IReadOnlyList<Evaluacion>> Asignar(string? justificacion, params MiembroCandidato[] elegidos) =>
        AsignarIds(justificacion, elegidos.Select(e => e.UsuarioId).ToArray());

    public Result<IReadOnlyList<Evaluacion>> AsignarIds(string? justificacion, params UsuarioId[] elegidos) =>
        Servicio.Asignar(
            new SolicitudDeAsignacion(Postulacion, Postulante, elegidos, justificacion),
            Comite, Ciclo, Existentes, Conflictos, Coordinador, Ahora);

    public IReadOnlyList<UsuarioId> Disponibles() =>
        Servicio.EvaluadoresDisponibles(Comite, Existentes, Conflictos).Select(m => m.UsuarioId).ToList();

    /// <summary>Una evaluación ya existente de la postulación, en el estado dado.</summary>
    public Evaluacion Existente(MiembroCandidato evaluador, EstadoEvaluacion estado, MotivoDeAnulacion? motivo = null)
    {
        var evaluacion = Evaluacion.Restaurar(EvaluacionId.Nuevo(), Ciclo.Id, Ciclo.ProgramaId, Postulacion,
            evaluador.UsuarioId, estado, Postulante, motivo);
        Existentes.Add(evaluacion);
        return evaluacion;
    }
}
