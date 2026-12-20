using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Comportamientos;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Ascenso.Desembolsos.Application.ReportesFinancieros;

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
            c.AddOpenBehavior(typeof(AlcanceDelProgramaBehavior<,>));
            c.AddOpenBehavior(typeof(TransaccionBehavior<,>));
        });
        services.AddValidatorsFromAssembly(ensamblado);
        services.AddScoped<GeneradorDeReporteFinanciero>();

        // Servicio de dominio sin estado: una estrategia por modalidad (OCP).
        services.AddSingleton<IEstrategiaDeCalendario, EstrategiaMensual>();
        services.AddSingleton<IEstrategiaDeCalendario, EstrategiaPorSemestre>();
        services.AddSingleton<IEstrategiaDeCalendario, EstrategiaPagoDirectoALaUniversidad>();
        services.AddSingleton<PlanificadorDeCalendario>();
        services.AddScoped<IConciliadorDePagos, ConciliadorDePagos>();
        return services;
    }
}
