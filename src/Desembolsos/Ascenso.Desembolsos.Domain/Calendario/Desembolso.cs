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
        EstadoDesembolso estado, DesembolsoId? desembolsoOrigenId,
        DatosDelPago? pago = null, DateTimeOffset? confirmadoEn = null)
    {
        Id = id;
        Monto = monto;
        FechaProgramada = fechaProgramada;
        Destinatario = destinatario;
        Estado = estado;
        DesembolsoOrigenId = desembolsoOrigenId;
        Pago = pago;
        ConfirmadoEn = confirmadoEn;
    }

    public DesembolsoId Id { get; }
    /// <summary>Monto programado; al confirmar un pago parcial pasa a ser el monto efectivamente pagado.</summary>
    public Dinero Monto { get; private set; }
    public DateOnly FechaProgramada { get; }
    public Destinatario Destinatario { get; }
    public EstadoDesembolso Estado { get; private set; }
    public DesembolsoId? DesembolsoOrigenId { get; }
    public DatosDelPago? Pago { get; private set; }
    public DateTimeOffset? ConfirmadoEn { get; private set; }

    internal static Desembolso Programar(
        Dinero monto, DateOnly fecha, Destinatario destinatario, DesembolsoId? origen = null) =>
        new(DesembolsoId.Nuevo(), monto, fecha, destinatario, EstadoDesembolso.Programado, origen);

    /// <summary>Solo para repositorios y pruebas: recompone una entidad ya existente, sin eventos ni validaciones.</summary>
    internal static Desembolso Reconstituir(
        DesembolsoId id, Dinero monto, DateOnly fechaProgramada, Destinatario destinatario,
        EstadoDesembolso estado, DesembolsoId? desembolsoOrigenId,
        DatosDelPago? pago = null, DateTimeOffset? confirmadoEn = null) =>
        new(id, monto, fechaProgramada, destinatario, estado, desembolsoOrigenId, pago, confirmadoEn);

    /// <summary>Programado → Pagado (HU-43). Solo la raíz lo invoca, tras validar las invariantes.</summary>
    internal void MarcarPagado(DatosDelPago pago, DateTimeOffset ahora)
    {
        Monto = pago.Monto;
        Pago = pago;
        ConfirmadoEn = ahora;
        Estado = EstadoDesembolso.Pagado;
    }
}
