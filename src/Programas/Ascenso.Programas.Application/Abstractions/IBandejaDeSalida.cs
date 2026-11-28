using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Application.Abstractions;

/// <summary>
/// Puerto del outbox (D-A3-01; cambio técnico, design decisión 6): deja el evento de dominio listo para que salga del
/// servicio como evento de integración, en la misma transacción que el cambio. Lo implementa Infraestructura con la
/// traducción explícita de cada evento. Los casos de uso que publican por MediatR lo usan a través del manejador
/// genérico del outbox; los de la HU-26, que escriben su bitácora directamente, lo llaman explícitamente.
/// </summary>
public interface IBandejaDeSalida
{
    Task AgregarAsync(DomainEvent evento, Guid actorId, string actorRol, CancellationToken ct = default);
}

public static class BandejaDeSalidaExtensions
{
    /// <summary>Entrega a la bandeja todos los eventos pendientes del agregado, con el usuario actual, y los limpia.</summary>
    public static async Task EntregarEventosAsync(
        this IBandejaDeSalida bandeja, AggregateRoot agregado, IUsuarioActual actual, CancellationToken ct)
    {
        foreach (var evento in agregado.EventosDominio.ToList())
            await bandeja.AgregarAsync(evento, actual.UsuarioId, actual.Rol, ct);

        agregado.LimpiarEventos();
    }
}
