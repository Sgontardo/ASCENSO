using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;

namespace Ascenso.Evaluacion.Domain.ListasDeEspera;

/// <summary>
/// Entrada de una postulación dentro de la lista de espera del ciclo (entidad interna de <see cref="ListaDeEspera"/>).
/// Conserva la posición notificada al postulante aunque la entrada pase a <see cref="EstadoDeEntradaEnListaDeEspera.Llamada"/>
/// (HU-24 CA-24.6, RD-104).
/// </summary>
public sealed class EntradaDeListaDeEspera
{
    private EntradaDeListaDeEspera() { } // EF Core

    internal EntradaDeListaDeEspera(
        PostulacionId postulacionId,
        PostulanteId postulanteId,
        string nombreDelPostulante,
        int posicion,
        Puntaje puntajeConsolidado,
        Dinero montoEstimado,
        string identificacion = "",
        Guid? universidadId = null,
        Guid? carreraId = null)
    {
        PostulacionId = postulacionId;
        PostulanteId = postulanteId;
        NombreDelPostulante = nombreDelPostulante;
        Posicion = posicion;
        PuntajeConsolidado = puntajeConsolidado;
        MontoEstimado = montoEstimado;
        Estado = EstadoDeEntradaEnListaDeEspera.EnEspera;
        Identificacion = identificacion;
        UniversidadId = universidadId;
        CarreraId = carreraId;
    }

    public PostulacionId PostulacionId { get; private set; }
    public PostulanteId PostulanteId { get; private set; }
    public string NombreDelPostulante { get; private set; } = string.Empty;
    public int Posicion { get; private set; }
    public Puntaje PuntajeConsolidado { get; private set; } = null!;
    public Dinero MontoEstimado { get; private set; } = Dinero.Cero;
    public EstadoDeEntradaEnListaDeEspera Estado { get; private set; }
    public DateTimeOffset? PropuestaEn { get; private set; }
    public Dinero? MontoLiberadoPropuesta { get; private set; }
    public DateTimeOffset? LlamadaEn { get; private set; }
    public Guid? OfertaQueOriginoLlamadaId { get; private set; }

    /// <summary>Identificación del postulante para el otorgamiento (aditivo, HU-24, RF-10).</summary>
    public string Identificacion { get; private set; } = string.Empty;

    /// <summary>Universidad de destino del otorgamiento (aditivo, HU-24, RF-10).</summary>
    public Guid? UniversidadId { get; private set; }

    /// <summary>Carrera de destino del otorgamiento (aditivo, HU-24, RF-10).</summary>
    public Guid? CarreraId { get; private set; }

    /// <summary>Marca la entrada como propuesta sin emitir oferta alguna (HU-24 CA-24.3, RD-103).</summary>
    internal void Proponer(DateTimeOffset ahora, Dinero montoLiberado)
    {
        Estado = EstadoDeEntradaEnListaDeEspera.Propuesta;
        PropuestaEn = ahora;
        MontoLiberadoPropuesta = montoLiberado;
    }

    /// <summary>Retira la entrada de las pendientes al emitirse su oferta, sin renumerar (HU-24 paso 7, RD-104).</summary>
    internal void MarcarLlamada(DateTimeOffset ahora, Guid? ofertaId)
    {
        Estado = EstadoDeEntradaEnListaDeEspera.Llamada;
        LlamadaEn = ahora;
        OfertaQueOriginoLlamadaId = ofertaId;
    }

    internal void RestaurarTrasReversion()
    {
        Estado = PropuestaEn.HasValue ? EstadoDeEntradaEnListaDeEspera.Propuesta : EstadoDeEntradaEnListaDeEspera.EnEspera;
        LlamadaEn = null;
        OfertaQueOriginoLlamadaId = null;
    }

    /// <summary>
    /// Marca la entrada como rechazada al cerrarse la lista vencida por falta de cupo o presupuesto
    /// (HU-25 CA-25.1, CA-25.3, RD-108). Conserva la posición y la propuesta previa para trazabilidad.
    /// </summary>
    internal void MarcarRechazada()
    {
        Estado = EstadoDeEntradaEnListaDeEspera.Rechazada;
    }

    internal ResumenDeEntradaDeListaDeEspera Resumir() =>
        new(PostulacionId, PostulanteId, NombreDelPostulante, Posicion, PuntajeConsolidado.Valor, MontoEstimado.Valor);
}
