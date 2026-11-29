using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.ListasDeEspera;

/// <summary>Estado de una entrada de la lista de espera (HU-24 paso 7; HU-25 CA-25.1).</summary>
public enum EstadoDeEntradaEnListaDeEspera
{
    EnEspera = 1,
    Propuesta = 2,
    Llamada = 3,
    Rechazada = 4
}

/// <summary>Motivo por el que Área 3/4 libera cupo y presupuesto (HU-24, RD-103).</summary>
public enum MotivoDeLiberacionDeCupo
{
    OfertaRechazada = 1,
    OfertaExpirada = 2,
    BecaRevocada = 3
}

/// <summary>Resultado de intentar proponer la siguiente postulación al liberarse cupo (HU-24, FA-1 a FA-3).</summary>
public enum ResultadoDePropuesta
{
    PropuestaEmitida = 1,
    ListaVacia = 2,
    PresupuestoInsuficiente = 3,
    ListaVencidaOCerrada = 4
}

/// <summary>
/// Detalle de una entrada incluido en <see cref="ListaDeEsperaConformada"/> para que Comunicaciones notifique a
/// cada postulante su posición y la vigencia sin volver a consultar Evaluación ni Postulaciones (CA-24.6, RD-102).
/// </summary>
public sealed record ResumenDeEntradaDeListaDeEspera(
    PostulacionId PostulacionId,
    PostulanteId PostulanteId,
    string NombreDelPostulante,
    int Posicion,
    decimal PuntajeConsolidado,
    decimal MontoEstimado);

/// <summary>Errores esperados del negocio del agregado ListaDeEspera (HU-24).</summary>
public static class ListaDeEsperaErrors
{
    /// <summary>RD-102: solo un ranking Emitido con vigencia fijada puede conformar la lista de espera.</summary>
    public static readonly Error RankingNoEmitido = new(
        "ListaDeEspera.RankingNoEmitido",
        "La lista de espera solo puede conformarse cuando el ranking está emitido y tiene una vigencia fijada.");

    /// <summary>No existe una lista de espera conformada para el ciclo.</summary>
    public static readonly Error NoEncontrado = new(
        "ListaDeEspera.NoEncontrado",
        "No existe una lista de espera conformada para este ciclo.");

    /// <summary>HU-25: solo se cierra una lista cuya fecha de vigencia ya llegó (RD-105).</summary>
    public static readonly Error AunVigente = new(
        "ListaDeEspera.AunVigente",
        "La lista de espera aún está vigente: solo puede cerrarse al llegar su fecha de vigencia.");
}
