using System.Text.Json;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.Extensions.Logging;

namespace Ascenso.Desembolsos.Infrastructure.Mensajeria;

/// <summary>Manejador interno que procesa un mensaje del outbox al despacharlo (notificaciones y proyecciones locales).</summary>
public interface IManejadorDeOutbox
{
    bool PuedeManejar(string tipoEvento);
    Task ManejarAsync(OutboxFila mensaje, CancellationToken ct = default);
}

/// <summary>Aviso estructurado al Becario ante una falla o devolución de desembolso (HU-44 decisión 5).</summary>
public sealed record AvisoDeIncidenciaDePago(
    Guid EventoId,
    string TipoEvento,
    Guid BecaId,
    Guid BecarioId,
    Guid DesembolsoId,
    string Motivo,
    string AccionEsperada,
    DateTimeOffset OcurridoEn);

/// <summary>Puerto de salida de los manejadores del outbox que notifican al Becario incidencias de pago.</summary>
public interface INotificadorDeIncidenciasAlBecario
{
    Task NotificarAsync(AvisoDeIncidenciaDePago aviso, CancellationToken ct = default);
}

public sealed class NotificadorDeIncidenciasEnLog : INotificadorDeIncidenciasAlBecario
{
    private readonly ILogger<NotificadorDeIncidenciasEnLog> _logger;

    public NotificadorDeIncidenciasEnLog(ILogger<NotificadorDeIncidenciasEnLog> logger) => _logger = logger;

    public Task NotificarAsync(AvisoDeIncidenciaDePago aviso, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "Aviso al becario {BecarioId} por {TipoEvento} ({DesembolsoId}): motivo='{Motivo}', acción='{AccionEsperada}'",
            aviso.BecarioId, aviso.TipoEvento, aviso.DesembolsoId, aviso.Motivo, aviso.AccionEsperada);
        return Task.CompletedTask;
    }
}

/// <summary>
/// HU-44 tarea 3.3 (decisión 5): manejador del outbox para <see cref="DesembolsoFallido"/> y <see cref="DesembolsoDevuelto"/>
/// que verifica y despacha el aviso al Becario con el motivo y la acción esperada (verificar sus datos de pago).
/// </summary>
public sealed class ManejadorOutboxDeIncidenciaDePago : IManejadorDeOutbox
{
    private readonly INotificadorDeIncidenciasAlBecario _notificador;

    public ManejadorOutboxDeIncidenciaDePago(INotificadorDeIncidenciasAlBecario notificador) =>
        _notificador = notificador;

    public bool PuedeManejar(string tipoEvento) =>
        tipoEvento is nameof(DesembolsoFallido) or nameof(DesembolsoDevuelto);

    public Task ManejarAsync(OutboxFila mensaje, CancellationToken ct = default)
    {
        using var doc = JsonDocument.Parse(mensaje.PayloadJson);
        var raiz = doc.RootElement;

        var becaId = raiz.GetProperty("becaId").GetGuid();
        var becarioId = raiz.GetProperty("becarioId").GetGuid();
        var desembolsoId = raiz.GetProperty("desembolsoId").GetGuid();
        var motivo = raiz.GetProperty("motivo").GetString();
        var accion = raiz.TryGetProperty("accionEsperada", out var propAccion)
            ? propAccion.GetString()
            : AccionesDeNotificacion.VerificarDatosDePago;

        if (string.IsNullOrWhiteSpace(motivo) || string.IsNullOrWhiteSpace(accion))
            throw new InvalidOperationException(
                $"El mensaje {mensaje.TipoEvento} ({mensaje.Id}) carece de motivo o acción esperada para notificar al becario.");

        return _notificador.NotificarAsync(new AvisoDeIncidenciaDePago(
            mensaje.Id, mensaje.TipoEvento, becaId, becarioId, desembolsoId, motivo, accion, mensaje.CreadoEn), ct);
    }
}
