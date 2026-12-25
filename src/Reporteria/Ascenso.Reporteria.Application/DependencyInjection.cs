using Ascenso.Reporteria.Application.Comportamientos;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Reporteria.Application;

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
            cfg.AddOpenBehavior(typeof(AccesoDenegadoBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidacionBehavior<,>));
            cfg.AddOpenBehavior(typeof(TransaccionBehavior<,>));
        });

        services.AddValidatorsFromAssembly(ensamblado, includeInternalTypes: true);

        return services;
    }
}
