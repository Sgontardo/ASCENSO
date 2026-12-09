using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Behaviors;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.GestionDeBecas.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddGestionDeBecasApplication(
        this IServiceCollection services,
        OpcionesDeGestionDeBecas? opciones = null)
    {
        var ensamblado = typeof(ReferenciaDeEnsamblado).Assembly;

        services.TryAddSingleton(opciones ?? new OpcionesDeGestionDeBecas());
        services.AddValidatorsFromAssembly(ensamblado, includeInternalTypes: true);

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(ensamblado);
            cfg.AddOpenBehavior(typeof(RegistroTecnicoBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidacionBehavior<,>));
            cfg.AddOpenBehavior(typeof(TransaccionBehavior<,>));
        });

        return services;
    }
}
