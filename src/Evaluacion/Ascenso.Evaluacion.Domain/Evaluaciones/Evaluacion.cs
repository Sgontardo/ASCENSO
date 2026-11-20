using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>
/// Revisión de una postulación por un evaluador: un agregado por par postulación–evaluador
/// (docs/ddd/area-2/08-agregado-evaluacion.md).
/// <para>
/// HU-14: anulación por desactivación del miembro (CA-14.4). HU-16: nace Asignada con <see cref="Asignar"/>.
/// Las HU-17 y HU-18 agregan la declaración de conflicto, el borrador y el envío.
/// </para>
/// </summary>
public sealed class Evaluacion : RaizDeAgregado
{
    private Evaluacion() { } // EF Core

    private Evaluacion(
        EvaluacionId id, CicloId cicloId, ProgramaId programaId, PostulacionId postulacionId,
        PostulanteId postulanteId, UsuarioId evaluadorId, EstadoEvaluacion estado)
    {
        Id = id;
        CicloId = cicloId;
        ProgramaId = programaId;
        PostulacionId = postulacionId;
        PostulanteId = postulanteId;
        EvaluadorId = evaluadorId;
        Estado = estado;
    }

    public EvaluacionId Id { get; private set; }
    public CicloId CicloId { get; private set; }
    public ProgramaId ProgramaId { get; private set; }
    public PostulacionId PostulacionId { get; private set; }

    /// <summary>Postulante de la postulación: excluye a los evaluadores con conflicto declarado con él (RD-52).</summary>
    public PostulanteId PostulanteId { get; private set; }
    public UsuarioId EvaluadorId { get; private set; }
    public EstadoEvaluacion Estado { get; private set; }
    public MotivoDeAnulacion? MotivoDeAnulacion { get; private set; }
    public DateTimeOffset? AnuladaEn { get; private set; }

    /// <summary>Momento de la asignación (HU-16); null en evaluaciones restauradas sin ella.</summary>
    public DateTimeOffset? AsignadaEn { get; private set; }

    /// <summary>Una evaluación Anulada no cuenta para el mínimo ni para el consolidado (RD-07).</summary>
    public bool EsValida => Estado != EstadoEvaluacion.Anulada;

    /// <summary>
    /// Fábrica (HU-16 paso 7): una evaluación Asignada por par postulación–evaluador, con
    /// <see cref="EvaluadorAsignado"/> para la bitácora y la notificación con la fecha límite de revisión.
    /// Las reglas de quién puede asignarse viven en <see cref="ServicioDeAsignacion"/>.
    /// </summary>
    public static Evaluacion Asignar(
        CicloId cicloId, ProgramaId programaId, PostulacionId postulacionId, PostulanteId postulanteId,
        UsuarioId evaluadorId, FechaLimite fechaLimite, DateTimeOffset ahora)
    {
        var evaluacion = new Evaluacion(EvaluacionId.Nuevo(), cicloId, programaId, postulacionId, postulanteId,
            evaluadorId, EstadoEvaluacion.Asignada) { AsignadaEn = ahora };

        evaluacion.Registrar(new EvaluadorAsignado(
            evaluacion.Id, programaId, cicloId, postulacionId, evaluadorId, fechaLimite.Valor, ahora));
        return evaluacion;
    }

    /// <summary>
    /// Crea una evaluación en un estado dado, sin eventos. Solo para pruebas y carga de datos mientras no
    /// existan los métodos de las HU-17 y HU-18 (p. ej. una Anulada por <see cref="Evaluaciones.MotivoDeAnulacion.Conflicto"/>).
    /// </summary>
    internal static Evaluacion Restaurar(
        EvaluacionId id, CicloId cicloId, ProgramaId programaId, PostulacionId postulacionId,
        UsuarioId evaluadorId, EstadoEvaluacion estado,
        PostulanteId postulanteId = default, MotivoDeAnulacion? motivoDeAnulacion = null) =>
        new(id, cicloId, programaId, postulacionId, postulanteId, evaluadorId, estado)
        {
            MotivoDeAnulacion = motivoDeAnulacion
        };

    /// <summary>
    /// Anula la evaluación porque su evaluador fue desactivado del comité (HU-14 FA-3, CA-14.4, RD-39).
    /// Solo aplica a evaluaciones Asignadas o En borrador; las Enviadas se conservan.
    /// </summary>
    public Result AnularPorDesactivacionDelMiembro(DateTimeOffset ahora)
    {
        if (Estado is not (EstadoEvaluacion.Asignada or EstadoEvaluacion.EnBorrador))
            return EvaluacionErrors.TransicionNoPermitida;

        Estado = EstadoEvaluacion.Anulada;
        MotivoDeAnulacion = Evaluaciones.MotivoDeAnulacion.MiembroDesactivado;
        AnuladaEn = ahora;

        Registrar(new EvaluacionAnulada(
            Id, ProgramaId, PostulacionId, EvaluadorId, Evaluaciones.MotivoDeAnulacion.MiembroDesactivado, ahora));
        return Result.Exito();
    }
}
