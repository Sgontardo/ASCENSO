using Ascenso.Desembolsos.Application.Comportamientos;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Application;

public static class DependencyInjection
{
    public static IServiceCollection AgregarAplicacion(this IServiceCollection services)
    {
        var ensamblado = typeof(AssemblyReference).Assembly;

        services.AddMediatR(c =>
        {
            c.RegisterServicesFromAssembly(ensamblado);
            // El orden de registro es de afuera hacia adentro: log → validación → transacción.
            c.AddOpenBehavior(typeof(RegistroTecnicoBehavior<,>));
            c.AddOpenBehavior(typeof(ValidacionBehavior<,>));
            c.AddOpenBehavior(typeof(TransaccionBehavior<,>));
        });
        services.AddValidatorsFromAssembly(ensamblado);
        return services;
    }
}
