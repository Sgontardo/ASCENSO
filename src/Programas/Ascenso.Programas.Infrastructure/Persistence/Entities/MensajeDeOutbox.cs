namespace Ascenso.Programas.Infrastructure.Persistence.Entities;

/// <summary>
/// Mensaje de integración pendiente de entregar (outbox, D-A3-01). Se guarda en la misma transacción que el cambio
/// que lo origina y lo envía <c>DespachadorDeOutbox</c>. <see cref="Id"/> es el <c>eventoId</c> del sobre.
/// </summary>
public sealed class MensajeDeOutbox
{
    public Guid Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public DateTimeOffset OcurridoEn { get; set; }
    public string Correlacion { get; set; } = string.Empty;
    public string Contenido { get; set; } = "{}";
    public DateTimeOffset? EnviadoEn { get; set; }
    public int Intentos { get; set; }
    public string? UltimoError { get; set; }
}
