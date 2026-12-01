namespace Ascenso.Programas.Application.Abstractions;

/// <summary>
/// Puerto para despacho de notificaciones a usuarios (2.1.5, CA-26.5; HU-27 CA-27.1).
/// Se usa fuera de la decisión de negocio: una falla de envío no revierte el cambio.
/// </summary>
public interface INotificador
{
    Task NotificarCoordinadorAsync(
        Guid coordinadorId,
        string nombrePrograma,
        string accionRequerida,
        CancellationToken ct = default);

    /// <summary>HU-27: aviso a la Dirección de un programa pendiente de aprobación.</summary>
    Task NotificarDireccionAsync(
        Guid programaId,
        string nombrePrograma,
        string accionRequerida,
        CancellationToken ct = default);
}
