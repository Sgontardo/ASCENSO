using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.ListasDeEspera;

/// <summary>
/// Se conformó la lista de espera del ciclo al emitirse el ranking, con la vigencia y el detalle por postulante
/// para notificar a cada uno (HU-24 CA-24.1, CA-24.6, RD-102).
/// </summary>
public sealed record ListaDeEsperaConformada(
    CicloId CicloId,
    ProgramaId ProgramaId,
    DateOnly VigenciaHasta,
    IReadOnlyList<ResumenDeEntradaDeListaDeEspera> Entradas,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>
/// Se propuso la siguiente postulación de la lista al liberarse cupo y presupuesto; el Coordinador decide en
/// Área 3 y el sistema nunca emite la oferta automáticamente (HU-24 CA-24.3, CA-24.4, D-06, RD-103).
/// </summary>
public sealed record PostulanteDeListaDeEsperaPropuesto(
    CicloId CicloId,
    ProgramaId ProgramaId,
    PostulacionId PostulacionId,
    PostulanteId PostulanteId,
    string NombreDelPostulante,
    int Posicion,
    decimal PuntajeConsolidado,
    decimal MontoEstimado,
    decimal MontoLiberado,
    MotivoDeLiberacionDeCupo Motivo,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn)
{
    /// <summary>Identificación del postulante para el otorgamiento (HU-24, RF-10). Aditivo.</summary>
    public string Identificacion { get; init; } = string.Empty;

    /// <summary>Universidad de destino para el otorgamiento (HU-24, RF-10). Aditivo.</summary>
    public Guid? UniversidadId { get; init; }

    /// <summary>Carrera de destino para el otorgamiento (HU-24, RF-10). Aditivo.</summary>
    public Guid? CarreraId { get; init; }

    /// <summary>Periodo académico del ciclo del otorgamiento (HU-24, RF-10). Aditivo.</summary>
    public Guid? PeriodoAcademicoId { get; init; }
}

/// <summary>
/// Se liberó cupo y presupuesto sin entradas En espera en la lista: el cupo se reintegra al programa
/// (HU-24 FA-1, RD-105).
/// </summary>
public sealed record CupoReintegradoPorListaVacia(
    CicloId CicloId,
    ProgramaId ProgramaId,
    decimal MontoLiberado,
    MotivoDeLiberacionDeCupo Motivo,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>
/// El presupuesto liberado no alcanza ni a la primera entrada En espera de la lista; se informan ambos montos al
/// Coordinador (HU-24 FA-2, RD-105).
/// </summary>
public sealed record PresupuestoLiberadoInsuficienteParaListaDeEspera(
    CicloId CicloId,
    ProgramaId ProgramaId,
    decimal MontoLiberado,
    PostulacionId PrimeraPostulacionId,
    decimal MontoDeLaPrimera,
    MotivoDeLiberacionDeCupo Motivo,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>
/// Se cerró la lista de espera al llegar su vigencia: resumen para el aviso al Coordinador y la auditoría
/// (HU-25 CA-25.2, FA-1, RD-108).
/// </summary>
public sealed record ListaDeEsperaCerrada(
    CicloId CicloId,
    ProgramaId ProgramaId,
    DateOnly VigenciaHasta,
    int CantidadDeRechazadas,
    IReadOnlyList<PostulacionId> PostulacionesRechazadas,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
