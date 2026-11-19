namespace Becas.Application.Abstractions;

/// <summary>
/// Puerto para despacho de notificaciones a usuarios (2.1.5, CA-26.5).
/// </summary>
public interface INotificador
{
    Task NotificarCoordinadorAsync(
        Guid coordinadorId,
        string nombrePrograma,
        string accionRequerida,
        CancellationToken ct = default);
}
