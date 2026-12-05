namespace Ascenso.Evaluacion.Application.ListasDeEspera;

/// <summary>
/// Entrada activa de la lista de espera expuesta al Coordinador responsable: posición, postulante, puntaje
/// consolidado, monto estimado y estado (HU-24 FA-4, RD-107).
/// </summary>
public sealed record EntradaDeListaDeEsperaDto(
    Guid PostulacionId,
    Guid PostulanteId,
    string NombreDelPostulante,
    int Posicion,
    decimal PuntajeConsolidado,
    decimal MontoEstimado,
    string Estado,
    DateTimeOffset? PropuestaEn,
    decimal? MontoLiberadoPropuesta);

/// <summary>
/// Lista de espera del ciclo tal como la consulta el Coordinador responsable (HU-24 FA-4): vigencia, si está
/// vigente, vencida o cerrada, y las entradas pendientes en orden de posición; las ya llamadas y las rechazadas
/// se exponen aparte para trazabilidad (RD-104, RD-112).
/// </summary>
public sealed record ListaDeEsperaDto(
    Guid CicloId,
    Guid ProgramaId,
    DateOnly VigenciaHasta,
    string Estado,
    IReadOnlyList<EntradaDeListaDeEsperaDto> Entradas,
    IReadOnlyList<EntradaDeListaDeEsperaDto> Llamadas,
    IReadOnlyList<EntradaDeListaDeEsperaDto> Rechazadas);

/// <summary>Resultado de consumir un evento de liberación de cupo (HU-24 CA-24.3 a CA-24.5, FA-1 a FA-3).</summary>
public sealed record ResultadoDeLiberacionDto(
    string Resultado,
    bool YaProcesado,
    Guid? PostulacionId,
    int? Posicion);

/// <summary>Resultado de consumir <c>OfertaEmitida</c> para retirar la postulación de la lista (HU-24 RD-104).</summary>
public sealed record ResultadoDeRetiroDto(bool Procesado, bool Retirada);

/// <summary>Resultado del cierre automático de la lista vencida de un ciclo (HU-25 CA-25.1, FA-3, RD-110).</summary>
public sealed record ResultadoDeCierreDeListaDto(
    bool YaCerrada,
    int CantidadDeRechazadas,
    IReadOnlyList<Guid> Rechazadas);

/// <summary>Resumen del proceso programado que recorre los ciclos con lista vencida (HU-25 FA-3, RD-110).</summary>
public sealed record ResumenDeCierreDeListasDto(int Cerradas, int Fallidas);
