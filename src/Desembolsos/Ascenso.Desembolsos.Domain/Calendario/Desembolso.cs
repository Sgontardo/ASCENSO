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
        EstadoDesembolso estado, DesembolsoId? desembolsoOrigenId)
    {
        Id = id;
        Monto = monto;
        FechaProgramada = fechaProgramada;
        Destinatario = destinatario;
        Estado = estado;
        DesembolsoOrigenId = desembolsoOrigenId;
    }

    public DesembolsoId Id { get; }
    public Dinero Monto { get; }
    public DateOnly FechaProgramada { get; }
    public Destinatario Destinatario { get; }
    public EstadoDesembolso Estado { get; private set; }
    public DesembolsoId? DesembolsoOrigenId { get; }

    internal static Desembolso Programar(
        Dinero monto, DateOnly fecha, Destinatario destinatario, DesembolsoId? origen = null) =>
        new(DesembolsoId.Nuevo(), monto, fecha, destinatario, EstadoDesembolso.Programado, origen);

    /// <summary>Solo para repositorios y pruebas: recompone una entidad ya existente, sin eventos ni validaciones.</summary>
    internal static Desembolso Reconstituir(
        DesembolsoId id, Dinero monto, DateOnly fechaProgramada, Destinatario destinatario,
        EstadoDesembolso estado, DesembolsoId? desembolsoOrigenId) =>
        new(id, monto, fechaProgramada, destinatario, estado, desembolsoOrigenId);
}
