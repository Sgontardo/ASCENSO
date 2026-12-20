using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Calendario;

/// <summary>
/// Entidad interna del calendario. Sin setters públicos: el estado solo cambia por métodos de la raíz
/// (HU-43 a HU-48). Guarda el Destinatario, no los datos bancarios (CA-41.6).
/// </summary>
public sealed class Desembolso
{
    private Desembolso(
        DesembolsoId id, Dinero monto, DateOnly fechaProgramada, Destinatario destinatario,
        EstadoDesembolso estado, DesembolsoId? desembolsoOrigenId, bool esRemanenteParcial = false,
        DatosDelPago? pago = null, DateTimeOffset? confirmadoEn = null,
        FallaRegistrada? falla = null, DevolucionRegistrada? devolucion = null,
        CausaDeCancelacion? causaDeCancelacion = null, DateTimeOffset? canceladoEn = null)
    {
        Id = id;
        Monto = monto;
        FechaProgramada = fechaProgramada;
        Destinatario = destinatario;
        Estado = estado;
        DesembolsoOrigenId = desembolsoOrigenId;
        EsRemanenteParcial = esRemanenteParcial;
        Pago = pago;
        ConfirmadoEn = confirmadoEn;
        Falla = falla;
        Devolucion = devolucion;
        CausaDeCancelacion = causaDeCancelacion;
        CanceladoEn = canceladoEn;
    }

    public DesembolsoId Id { get; }
    /// <summary>Monto programado; al confirmar un pago parcial pasa a ser el monto efectivamente pagado.</summary>
    public Dinero Monto { get; private set; }
    public DateOnly FechaProgramada { get; private set; }
    public Destinatario Destinatario { get; }
    public EstadoDesembolso Estado { get; private set; }
    public DesembolsoId? DesembolsoOrigenId { get; }
    public bool EsRemanenteParcial { get; }
    public DatosDelPago? Pago { get; private set; }
    public DateTimeOffset? ConfirmadoEn { get; private set; }
    public FallaRegistrada? Falla { get; private set; }
    public DevolucionRegistrada? Devolucion { get; private set; }
    public CausaDeCancelacion? CausaDeCancelacion { get; private set; }
    public DateTimeOffset? CanceladoEn { get; private set; }

    internal static Desembolso Programar(
        Dinero monto, DateOnly fecha, Destinatario destinatario,
        DesembolsoId? origen = null, bool esRemanenteParcial = false) =>
        new(DesembolsoId.Nuevo(), monto, fecha, destinatario, EstadoDesembolso.Programado, origen, esRemanenteParcial);

    internal static Desembolso Detener(
        Dinero monto, DateOnly fecha, Destinatario destinatario, DesembolsoId origen) =>
        new(DesembolsoId.Nuevo(), monto, fecha, destinatario, EstadoDesembolso.Detenido, origen);

    /// <summary>Solo para repositorios y pruebas: recompone una entidad ya existente, sin eventos ni validaciones.</summary>
    internal static Desembolso Reconstituir(
        DesembolsoId id, Dinero monto, DateOnly fechaProgramada, Destinatario destinatario,
        EstadoDesembolso estado, DesembolsoId? desembolsoOrigenId,
        DatosDelPago? pago = null, DateTimeOffset? confirmadoEn = null,
        FallaRegistrada? falla = null, DevolucionRegistrada? devolucion = null,
        CausaDeCancelacion? causaDeCancelacion = null, DateTimeOffset? canceladoEn = null,
        bool esRemanenteParcial = false) =>
        new(id, monto, fechaProgramada, destinatario, estado, desembolsoOrigenId, esRemanenteParcial,
            pago, confirmadoEn, falla, devolucion, causaDeCancelacion, canceladoEn);

    /// <summary>Monto neto que realmente llegó y permanece pagado (CA-44.6, INV-CAL-13).</summary>
    public Dinero MontoEfectivamentePagado() => Estado switch
    {
        EstadoDesembolso.Pagado => Pago?.Monto ?? Monto,
        EstadoDesembolso.Devuelto or EstadoDesembolso.Cancelado when Devolucion is not null =>
            (Pago?.Monto ?? Monto).Restar(Devolucion.MontoDevuelto).Valor,
        _ => Dinero.Cero(Monto.Moneda)
    };

    /// <summary>Monto pendiente por reprogramar o cancelar en un Fallido o Devuelto (total en falla, devuelto en devolución).</summary>
    public Dinero MontoPendienteDeResolver() => Estado switch
    {
        EstadoDesembolso.Fallido => Monto,
        EstadoDesembolso.Devuelto => Devolucion?.MontoDevuelto ?? Monto,
        _ => Dinero.Cero(Monto.Moneda)
    };

    /// <summary>Lo que este desembolso ocupa del tope del periodo (INV-CAL-01, incluido remanente de devolución parcial).</summary>
    internal Dinero MontoQueCuentaEnElTope() => Estado switch
    {
        EstadoDesembolso.Programado or EstadoDesembolso.Detenido => Monto,
        EstadoDesembolso.Pagado => Pago?.Monto ?? Monto,
        EstadoDesembolso.Devuelto or EstadoDesembolso.Cancelado when Devolucion is not null =>
            (Pago?.Monto ?? Monto).Restar(Devolucion.MontoDevuelto).Valor,
        _ => Dinero.Cero(Monto.Moneda)
    };

    /// <summary>Programado → Pagado (HU-43). Solo la raíz lo invoca, tras validar las invariantes.</summary>
    internal void MarcarPagado(DatosDelPago pago, DateTimeOffset ahora)
    {
        ExigirTransicion(EstadoDesembolso.Pagado);
        Monto = pago.Monto;
        Pago = pago;
        ConfirmadoEn = ahora;
        Estado = EstadoDesembolso.Pagado;
    }

    /// <summary>Programado → Fallido (HU-44 FA-1). Solo la raíz lo invoca.</summary>
    internal void MarcarFallido(FallaRegistrada falla)
    {
        ExigirTransicion(EstadoDesembolso.Fallido);
        Falla = falla;
        Estado = EstadoDesembolso.Fallido;
    }

    /// <summary>Pagado → Devuelto (HU-44). Solo la raíz lo invoca.</summary>
    internal void MarcarDevuelto(DevolucionRegistrada devolucion)
    {
        ExigirTransicion(EstadoDesembolso.Devuelto);
        Devolucion = devolucion;
        Estado = EstadoDesembolso.Devuelto;
    }

    /// <summary>Programado / Detenido / Fallido / Devuelto → Cancelado (HU-44, HU-47, HU-48). Solo la raíz lo invoca.</summary>
    internal void MarcarCancelado(CausaDeCancelacion causa, DateTimeOffset ahora)
    {
        ExigirTransicion(EstadoDesembolso.Cancelado);
        CausaDeCancelacion = causa;
        CanceladoEn = ahora;
        Estado = EstadoDesembolso.Cancelado;
    }

    internal void Reanudar(DateOnly hoy)
    {
        ExigirTransicion(EstadoDesembolso.Programado);
        if (FechaProgramada < hoy) FechaProgramada = hoy;
        Estado = EstadoDesembolso.Programado;
    }

    internal void Detener()
    {
        ExigirTransicion(EstadoDesembolso.Detenido);
        Estado = EstadoDesembolso.Detenido;
    }

    private void ExigirTransicion(EstadoDesembolso destino)
    {
        if (!Estado.PuedePasarA(destino))
            throw new InvalidOperationException($"Transición no permitida de {Estado} a {destino}.");
    }
}
