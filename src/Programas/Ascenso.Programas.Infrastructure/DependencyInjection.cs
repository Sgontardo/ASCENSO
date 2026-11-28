using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Donantes;
using Ascenso.Programas.Application.Programas.Aportes;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Infrastructure.Adapters;
using Ascenso.Programas.Infrastructure.Auditing;
using Ascenso.Programas.Infrastructure.Notifications;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Repositories;
using Ascenso.Programas.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // PostgreSQL de la base común (ascenso_programas); sin valores por defecto con credenciales (design decisión 2).
        var cadena = CadenaDeConexion.Desde(configuration);

        services.AddDbContext<BecasDbContext>(options => BecasDbContext.Opciones(options, cadena));

        services.AddScoped<IProgramaRepository, ProgramaRepository>();
        services.AddScoped<IProgramaDeBecaRepository, ProgramaDeBecaRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IBitacora, BitacoraWriter>();
        services.AddSingleton<INotificador, NotificadorAdapter>();
        services.AddSingleton<IReloj, SystemReloj>();
        services.AddScoped<IUsuarioActual, UsuarioActualContext>();

        services.AddSingleton<IPeriodoAcademicoReader, PeriodoAcademicoReader>();
        services.AddSingleton<IUsuarioReader, UsuarioReader>();

        // HU-29: el agregado Donante real reemplaza al lector simulado de la HU-26.
        services.AddScoped<DonanteRepository>();
        services.AddScoped<IDonanteRepository>(sp => sp.GetRequiredService<DonanteRepository>());
        services.AddScoped<IDonanteReader>(sp => sp.GetRequiredService<DonanteRepository>());
        services.AddScoped<IAportesReader, AportesReader>();

        return services;
    }

    /// <summary>
    /// HU-27 (tarea 4.3): catálogo simulado de universidades con convenio Vigente. Llamar solo en Development y
    /// pruebas; la HU-30 lo reemplaza por la lectura del agregado UniversidadAliada.
    /// </summary>
    public static IServiceCollection AddUniversidadesElegiblesSimuladas(this IServiceCollection services)
    {
        services.AddSingleton<IUniversidadesElegiblesReader, UniversidadesElegiblesSimuladas>();
        return services;
    }
}
