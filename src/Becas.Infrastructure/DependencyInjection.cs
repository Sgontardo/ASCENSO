using Becas.Application.Abstractions;
using Becas.Application.Donantes;
using Becas.Application.Programas.Aportes;
using Becas.Application.Programas.Abstractions;
using Becas.Infrastructure.Adapters;
using Becas.Infrastructure.Auditing;
using Becas.Infrastructure.Notifications;
using Becas.Infrastructure.Persistence;
using Becas.Infrastructure.Persistence.Repositories;
using Becas.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Becas.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        string? connectionString = null)
    {
        var connStr = connectionString ?? configuration.GetConnectionString("DefaultConnection") ?? "Data Source=becas.db";

        services.AddDbContext<BecasDbContext>(options =>
        {
            options.UseSqlite(connStr);
        });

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
