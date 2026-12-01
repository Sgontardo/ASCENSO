using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Application.Abstractions;

/// <summary>
/// Puerto del outbox (D-A3-01; cambio técnico, design decisión 6): deja el evento de dominio listo para que salga del
/// servicio como evento de integración, en la misma transacción que el cambio. Lo implementa Infraestructura con la
/// traducción explícita de cada evento. Los casos de uso publican por MediatR a través del manejador genérico
/// del outbox.
/// </summary>
public interface IBandejaDeSalida
{
    Task AgregarAsync(DomainEvent evento, Guid actorId, string actorRol, CancellationToken ct = default);
}
