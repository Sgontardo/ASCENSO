using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>
/// Revisión de una postulación por un evaluador: un agregado por par postulación–evaluador
/// (docs/ddd/area-2/08-agregado-evaluacion.md).
/// <para>
/// Versión mínima creada en la HU-14 para cumplir el CA-14.4: solo la transición de anulación por
/// desactivación del miembro. Las HU-16, HU-17 y HU-18 agregan la asignación, la declaración de
/// conflicto, el borrador y el envío.
/// </para>
/// </summary>
public sealed class Evaluacion : RaizDeAgregado
{
    private Evaluacion() { } // EF Core

    private Evaluacion(
        EvaluacionId id, CicloId cicloId, ProgramaId programaId, PostulacionId postulacionId,
        UsuarioId evaluadorId, EstadoEvaluacion estado)
    {
        Id = id;
        CicloId = cicloId;
        ProgramaId = programaId;
        PostulacionId = postulacionId;
        EvaluadorId = evaluadorId;
        Estado = estado;
    }

    public EvaluacionId Id { get; private set; }
    public CicloId CicloId { get; private set; }
    public ProgramaId ProgramaId { get; private set; }
    public PostulacionId PostulacionId { get; private set; }
    public UsuarioId EvaluadorId { get; private set; }
    public EstadoEvaluacion Estado { get; private set; }
    public MotivoDeAnulacion? MotivoDeAnulacion { get; private set; }
    public DateTimeOffset? AnuladaEn { get; private set; }

    /// <summary>Una evaluación Anulada no cuenta para el mínimo ni para el consolidado (RD-07).</summary>
    public bool EsValida => Estado != EstadoEvaluacion.Anulada;

    /// <summary>
    /// Crea una evaluación en un estado dado. Solo para pruebas y carga de datos mientras no existan
    /// las fábricas de la HU-16 (<c>Asignar</c>) y los métodos de la HU-18; no registra eventos.
    /// </summary>
    internal static Evaluacion Restaurar(
        EvaluacionId id, CicloId cicloId, ProgramaId programaId, PostulacionId postulacionId,
        UsuarioId evaluadorId, EstadoEvaluacion estado) =>
        new(id, cicloId, programaId, postulacionId, evaluadorId, estado);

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
