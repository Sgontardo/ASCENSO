using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Rankings;

/// <summary>Se consolidó o recalculó el ranking preliminar del ciclo (HU-20 paso 7, FA-6, RN-03).</summary>
public sealed record RankingConsolidado(
    CicloId CicloId,
    ProgramaId ProgramaId,
    int CantidadDePostulaciones,
    int UltimaPosicionDentro,
    int CantidadDeDiscrepancias,
    int CantidadDeCasosLimite,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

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
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>
/// Postulación rechazada al emitir el ranking por quedar bajo el puntaje mínimo de aprobación (HU-20 CA-20.6, RD-08, RF-29).
/// </summary>
public sealed record PostulacionRechazada(
    CicloId CicloId,
    ProgramaId ProgramaId,
    PostulacionId PostulacionId,
    PostulanteId PostulanteId,
    decimal PuntajeConsolidado,
    decimal PuntajeMinimo,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
