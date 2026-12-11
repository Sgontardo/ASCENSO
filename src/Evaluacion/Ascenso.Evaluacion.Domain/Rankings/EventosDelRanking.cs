using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Rankings;

/// <summary>Discrepancia pendiente incluida en el resumen de la consolidación (HU-21 paso 5, RD-88).</summary>
public sealed record ResumenDeDiscrepancia(
    PostulacionId PostulacionId,
    string NombreDelPostulante,
    decimal Diferencia,
    decimal Umbral);

/// <summary>Se consolidó o recalculó el ranking preliminar del ciclo (HU-20 paso 7, FA-6, RN-03).</summary>
public sealed record RankingConsolidado(
    CicloId CicloId,
    ProgramaId ProgramaId,
    int CantidadDePostulaciones,
    int UltimaPosicionDentro,
    int CantidadDeDiscrepancias,
    int CantidadDeCasosLimite,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn)
{
    private readonly IReadOnlyList<ResumenDeDiscrepancia> _discrepancias = Array.Empty<ResumenDeDiscrepancia>();

    /// <summary>
    /// Lista de discrepancias pendientes detectadas en esta ejecución (HU-21 CA-21.4, RD-88). Es aditiva: los
    /// mensajes anteriores sin el campo o con <c>null</c> se interpretan con lista vacía (RD-89).
    /// </summary>
    public IReadOnlyList<ResumenDeDiscrepancia> Discrepancias
    {
        get => _discrepancias;
        init => _discrepancias = value ?? Array.Empty<ResumenDeDiscrepancia>();
    }
}

/// <summary>Se detectó una discrepancia superior al umbral de la rúbrica al consolidar (HU-20 paso 3, HU-21).</summary>
public sealed record DiscrepanciaDetectada(
    CicloId CicloId,
    ProgramaId ProgramaId,
    PostulacionId PostulacionId,
    IReadOnlyList<decimal> Puntajes,
    decimal Diferencia,
    decimal Umbral,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>
/// Detalle de una postulación seleccionada en <see cref="RankingEmitido"/>, con los metadatos que exige el
/// otorgamiento del Área 3 (HU-20, RF-09). Es aditivo: el evento conserva <c>seleccionadas</c> como UUIDs.
/// </summary>
public sealed record SeleccionadaParaOtorgamiento(
    PostulacionId PostulacionId,
    PostulanteId PostulanteId,
    string NombreDelPostulante,
    string Identificacion,
    Guid? UniversidadId,
    Guid? CarreraId,
    Guid? PeriodoAcademicoId,
    bool TieneDiscrepancia);

/// <summary>
/// El Coordinador emitió el ranking definitivo del ciclo (HU-20 paso 10, RN-03, RN-09, RN-10).
/// Habilita otorgamiento (Área 3), lista de espera (HU-24) y auditoría (Área 6).
/// </summary>
public sealed record RankingEmitido(
    CicloId CicloId,
    ProgramaId ProgramaId,
    UsuarioId CoordinadorId,
    int UltimaPosicionDentro,
    int CupoUsado,
    decimal PresupuestoUsado,
    IReadOnlyList<PostulacionId> Seleccionadas,
    IReadOnlyList<PostulacionId> ListaDeEspera,
    IReadOnlyList<PostulacionId> RechazadasPorMinimo,
    DateOnly VigenciaListaDeEspera,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn)
{
    private readonly IReadOnlyList<SeleccionadaParaOtorgamiento> _detalleSeleccionadas =
        Array.Empty<SeleccionadaParaOtorgamiento>();

    /// <summary>
    /// Metadatos de otorgamiento de las seleccionadas (HU-20, RF-09). Es aditivo: los mensajes históricos sin el
    /// campo se interpretan con lista vacía y <c>seleccionadas</c> sigue siendo la fuente de los UUIDs.
    /// </summary>
    public IReadOnlyList<SeleccionadaParaOtorgamiento> DetalleSeleccionadas
    {
        get => _detalleSeleccionadas;
        init => _detalleSeleccionadas = value ?? Array.Empty<SeleccionadaParaOtorgamiento>();
    }
}

/// <summary>
/// Postulación rechazada al emitir el ranking por quedar bajo el puntaje mínimo de aprobación (HU-20 CA-20.6, RD-08,
/// RF-29) o al cerrarse la lista de espera por falta de cupo o presupuesto (HU-25 CA-25.1, RD-109).
/// </summary>
public sealed record PostulacionRechazada(
    CicloId CicloId,
    ProgramaId ProgramaId,
    PostulacionId PostulacionId,
    PostulanteId PostulanteId,
    decimal PuntajeConsolidado,
    decimal? PuntajeMinimo,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn)
{
    /// <summary>Motivo con el que HU-20 rechaza por quedar bajo el puntaje mínimo de aprobación.</summary>
    public const string MotivoPorPuntajeMinimo =
        "Puntaje consolidado por debajo del puntaje mínimo de aprobación";

    private readonly string _motivo = MotivoPorPuntajeMinimo;

    /// <summary>
    /// Motivo del rechazo. Es aditivo y retrocompatible (RD-109): los mensajes de HU-20 sin el campo conservan el
    /// motivo por puntaje mínimo; HU-25 lo fija en "No otorgada por falta de cupo o presupuesto".
    /// </summary>
    public string Motivo
    {
        get => _motivo;
        init => _motivo = string.IsNullOrWhiteSpace(value) ? MotivoPorPuntajeMinimo : value;
    }
}

/// <summary>
/// El Coordinador o la Jefatura del comité resolvió un caso límite (empate o presupuesto insuficiente) con
/// justificación (HU-23 CA-23.6, RD-96 a RD-100). Solo alimenta la bitácora/auditoría: no emite notificaciones.
/// </summary>
public sealed record CasoLimiteResuelto(
    CicloId CicloId,
    ProgramaId ProgramaId,
    CasoLimiteId CasoLimiteId,
    TipoDeCasoLimite Tipo,
    UsuarioId DecisorId,
    RolDecisor RolDecisor,
    IReadOnlyList<PostulacionId> PostulacionesInvolucradas,
    IReadOnlyList<PostulacionId> Seleccionadas,
    IReadOnlyList<JustificacionDeDecision> Justificaciones,
    string? JustificacionGeneral,
    IReadOnlyList<PostulacionId> OrdenListaDeEspera,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>Justificación de una postulación seleccionada al resolver un caso límite (HU-23 FA-3).</summary>
public sealed record JustificacionDeDecision(PostulacionId PostulacionId, string Justificacion);

/// <summary>
/// El Coordinador resolvió la discrepancia sin cambiar el consolidado, o el envío de la evaluación adicional la
/// resolvió en la misma operación (HU-22 CA-22.1, CA-22.2, RD-92). El actor es el Coordinador para una decisión
/// justificada y el miembro que envió la adicional para esa forma.
/// </summary>
public sealed record DiscrepanciaResuelta(
    CicloId CicloId,
    ProgramaId ProgramaId,
    PostulacionId PostulacionId,
    string Forma,
    string? Justificacion,
    EvaluacionId? EvaluacionAdicionalId,
    UsuarioId ActorId,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
