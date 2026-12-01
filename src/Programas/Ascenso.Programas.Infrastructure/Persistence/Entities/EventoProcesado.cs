namespace Ascenso.Programas.Infrastructure.Persistence.Entities;

/// <summary>
/// Evento de otro servicio ya recibido por <c>POST /internos/eventos</c> (design decisión 8). La clave es el
/// <c>eventoId</c> del sobre: si llega otra vez, se responde 200 sin volver a procesarlo.
/// </summary>
public sealed class EventoProcesado
{
    public Guid EventoId { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Origen { get; set; } = string.Empty;
    public DateTimeOffset ProcesadoEn { get; set; }
}
