namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

/// <summary>
/// Rastrea de forma independiente el estado de entrega de cada mensaje del outbox por destino HTTP
/// (Programas, Comunicaciones, Reportería), evitando que la caída de un receptor bloquee o duplique a los demás.
/// </summary>
public sealed class OutboxEntregaFila
{
    public const string EstadoPendiente = "Pendiente";
    public const string EstadoEntregado = "Entregado";
    public const string EstadoRechazado = "Rechazado";

    public Guid OutboxId { get; set; }
    public string Destino { get; set; } = string.Empty;
    public string Estado { get; set; } = EstadoPendiente;
    public int Intentos { get; set; }
    public string? UltimoError { get; set; }
    public DateTimeOffset? EntregadoEn { get; set; }
    public DateTimeOffset ActualizadoEn { get; set; }
}
