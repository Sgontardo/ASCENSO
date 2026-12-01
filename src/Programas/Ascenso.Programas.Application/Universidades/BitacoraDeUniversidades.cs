using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades.Events;
using MediatR;

namespace Ascenso.Programas.Application.Universidades;

/// <summary>
/// HU-30 (RN-03): bitácora de los eventos de la universidad aliada, en la misma transacción que el cambio. Nunca
/// guarda el correo ni el teléfono del contacto designado ni el número de cuenta completo.
/// </summary>
public abstract class BitacoraDeUniversidad<TEvento> : INotificationHandler<DomainEventNotification<TEvento>>
    where TEvento : DomainEvent
{
    private readonly IBitacora _bitacora;

    protected BitacoraDeUniversidad(IBitacora bitacora) => _bitacora = bitacora;

    protected abstract Guid UniversidadDe(TEvento evento);
    protected abstract object Datos(TEvento evento);

    /// <summary>Por defecto, la justificación de la operación; un evento que trae la suya (HU-31 FA-1) la usa.</summary>
    protected virtual string? JustificacionDe(TEvento evento, string? deLaOperacion) => deLaOperacion;

    public Task Handle(DomainEventNotification<TEvento> notificacion, CancellationToken ct)
    {
        var evento = notificacion.DomainEvent;
        return _bitacora.RegistrarAsync(new BitacoraEntry(
            Evento: typeof(TEvento).Name,
            ActorId: notificacion.ActorId,
            ActorRol: notificacion.ActorRol,
            FechaHora: evento.OcurridoEn,
            AgregadoId: UniversidadDe(evento),
            Justificacion: JustificacionDe(evento, notificacion.Justificacion),
            Datos: Datos(evento)), ct);
    }
}

public sealed class UniversidadAliadaRegistradaBitacoraHandler(IBitacora bitacora) : BitacoraDeUniversidad<UniversidadAliadaRegistrada>(bitacora)
{
    protected override Guid UniversidadDe(UniversidadAliadaRegistrada e) => e.UniversidadId;
    protected override object Datos(UniversidadAliadaRegistrada e) => new
    {
        e.Nombre,
        e.ConvenioId,
        Inicio = e.Inicio.ToString("yyyy-MM-dd"),
        Fin = e.Fin.ToString("yyyy-MM-dd"),
        Carreras = e.Carreras.Select(c => c.Nombre).ToList()
    };
}

public sealed class ConvenioRenovadoBitacoraHandler(IBitacora bitacora) : BitacoraDeUniversidad<ConvenioRenovado>(bitacora)
{
    protected override Guid UniversidadDe(ConvenioRenovado e) => e.UniversidadId;
    protected override object Datos(ConvenioRenovado e) => new
    {
        e.ConvenioId,
        e.ConvenioAnteriorId,
        Inicio = e.Inicio.ToString("yyyy-MM-dd"),
        Fin = e.Fin.ToString("yyyy-MM-dd")
    };
}

public sealed class ConvenioVencidoBitacoraHandler(IBitacora bitacora) : BitacoraDeUniversidad<ConvenioVencido>(bitacora)
{
    protected override Guid UniversidadDe(ConvenioVencido e) => e.UniversidadId;
    protected override object Datos(ConvenioVencido e) => new { e.ConvenioId, Fin = e.Fin.ToString("yyyy-MM-dd"), e.ProgramaIds };
}

public sealed class CarreraDelConvenioAgregadaBitacoraHandler(IBitacora bitacora) : BitacoraDeUniversidad<CarreraDelConvenioAgregada>(bitacora)
{
    protected override Guid UniversidadDe(CarreraDelConvenioAgregada e) => e.UniversidadId;
    protected override object Datos(CarreraDelConvenioAgregada e) => new { e.CarreraId, e.Nombre };
}

public sealed class CarreraDelConvenioRetiradaBitacoraHandler(IBitacora bitacora) : BitacoraDeUniversidad<CarreraDelConvenioRetirada>(bitacora)
{
    protected override Guid UniversidadDe(CarreraDelConvenioRetirada e) => e.UniversidadId;
    protected override object Datos(CarreraDelConvenioRetirada e) => new { e.CarreraId, e.Nombre };
}

public sealed class DatosBancariosDeLaUniversidadCambiadosBitacoraHandler(IBitacora bitacora)
    : BitacoraDeUniversidad<DatosBancariosDeLaUniversidadCambiados>(bitacora)
{
    protected override Guid UniversidadDe(DatosBancariosDeLaUniversidadCambiados e) => e.UniversidadId;
    protected override object Datos(DatosBancariosDeLaUniversidadCambiados e) => new { e.Banco, e.CuentaEnmascarada };
}
