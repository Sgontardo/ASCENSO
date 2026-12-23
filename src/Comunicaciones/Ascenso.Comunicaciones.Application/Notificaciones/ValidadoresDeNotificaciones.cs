using FluentValidation;

namespace Ascenso.Comunicaciones.Application.Notificaciones;

/// <summary>Paginación del centro de notificaciones (HU-62): la página empieza en 1 y el tamaño va de 1 a 100.</summary>
internal sealed class ValidadorDeMisNotificaciones : AbstractValidator<ObtenerMisNotificaciones>
{
    public static readonly string Mensaje = $"La página empieza en 1 y el tamaño va de 1 a {ConsultasDeNotificaciones.TamanoMaximo}.";

    public ValidadorDeMisNotificaciones()
    {
        RuleFor(c => c.Pagina).GreaterThanOrEqualTo(1).WithMessage(Mensaje);
        RuleFor(c => c.Tamano).InclusiveBetween(1, ConsultasDeNotificaciones.TamanoMaximo).WithMessage(Mensaje);
    }
}

/// <summary>Marcar como leída exige indicar la notificación.</summary>
internal sealed class ValidadorDeLectura : AbstractValidator<MarcarNotificacionLeida>
{
    public ValidadorDeLectura() =>
        RuleFor(c => c.NotificacionId).NotEmpty().WithMessage("Indique la notificación.");
}
