namespace Ascenso.Programas.Application.Tests.Events;

/// <summary>
/// Ayuda para verificar publicaciones hechas con <c>IPublisher.Publish(object)</c>:
/// los árboles de expresión de NSubstitute no admiten el operador <c>is</c>.
/// </summary>
internal static class NotificacionDe
{
    public static bool Es<TEvento>(object notificacion, Func<DomainEventNotification<TEvento>, bool> condicion)
        where TEvento : DomainEvent
        => notificacion is DomainEventNotification<TEvento> n && condicion(n);
}
