using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Comportamientos;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Comunicaciones.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registra MediatR con la cadena de behaviors (RegistroTecnico → Validacion → Transaccion), igual que la
    /// plantilla del Área 2, y los validadores del servicio.
    /// </summary>
    public static IServiceCollection AgregarAplicacion(this IServiceCollection services)
    {
        var ensamblado = typeof(DependencyInjection).Assembly;

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(ensamblado);
            cfg.AddOpenBehavior(typeof(RegistroTecnicoBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidacionBehavior<,>));
            cfg.AddOpenBehavior(typeof(TransaccionBehavior<,>));
        });

        services.AddValidatorsFromAssembly(ensamblado, includeInternalTypes: true);

        // HU-62: catálogo de notificaciones (ACL) y empuje en tiempo real al confirmarse cada notificación.
        services.AddSingleton<CatalogoDeNotificaciones>();
        services.AddScoped<IManejadorDeEvento<NotificacionCreada>, EmpujarNotificacionCreada>();

        // HU-63: qué eventos abren, cumplen y anulan los plazos de los recordatorios.
        services.AddSingleton<CatalogoDePlazos>();

        return services;
    }
}
