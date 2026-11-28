using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Donantes;
using Ascenso.Programas.Application.Programas.Aportes;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Infrastructure.Adapters;
using Ascenso.Programas.Infrastructure.Mensajeria;
using Hangfire;
using Hangfire.PostgreSql;
using MediatR;
using Microsoft.Extensions.Hosting;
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

        AgregarOutbox(services);
        AgregarDespachoDeEventos(services, configuration, cadena);

        return services;
    }

    public const string ClaveHangfireHabilitado = "Hangfire:Habilitado";

    /// <summary>
    /// Cambio técnico (design decisión 6): publicador según EVENTOS_DESTINOS y despacho del outbox cada minuto con
    /// Hangfire sobre PostgreSQL (esquema hangfire_programas). Hangfire se desactiva con Hangfire:Habilitado=false.
    /// </summary>
    private static void AgregarDespachoDeEventos(IServiceCollection services, IConfiguration configuracion, string cadena)
    {
        services.AddScoped<DespachadorDeOutbox>();
        services.AddTransient<TrabajoDespacharOutbox>();

        // Receptor de eventos de otros servicios (design decisión 8). Los manejadores por tipo llegan con la HU-33.
        services.AddScoped<ReceptorDeEventos>();

        var destinos = PublicadorDeIntegracionHttp.DestinosDesde(configuracion[PublicadorDeIntegracionHttp.ClaveDestinos]);
        if (destinos.Count == 0)
            services.AddScoped<IPublicadorDeIntegracion, PublicadorDeIntegracionEnLog>();
        else
        {
            services.AddHttpClient(nameof(PublicadorDeIntegracionHttp));
            services.AddScoped<IPublicadorDeIntegracion>(sp => new PublicadorDeIntegracionHttp(
                sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(PublicadorDeIntegracionHttp)), destinos));
        }

        if (!configuracion.GetValue(ClaveHangfireHabilitado, defaultValue: true))
            return;

        services.AddHangfire(hangfire => hangfire
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(
                opciones => opciones.UseNpgsqlConnection(cadena),
                new PostgreSqlStorageOptions { SchemaName = "hangfire_programas" }));
        services.AddHangfireServer();
        services.AddHostedService<RegistroDeTrabajosRecurrentes>();
    }

    /// <summary>
    /// Cambio técnico (design decisión 6): un <see cref="EscritorDeOutbox{TEvento}"/> cerrado por cada evento del
    /// dominio, para que MediatR lo invoque junto con los manejadores de bitácora, dentro de la transacción.
    /// </summary>
    private static void AgregarOutbox(IServiceCollection services)
    {
        services.AddSingleton<TraductorDeEventosDeIntegracion>();
        services.AddScoped<IBandejaDeSalida, BandejaDeSalidaEnOutbox>();

        var eventos = typeof(DomainEvent).Assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsClass: true } && typeof(DomainEvent).IsAssignableFrom(t));
        foreach (var evento in eventos)
        {
            var notificacion = typeof(DomainEventNotification<>).MakeGenericType(evento);
            services.AddTransient(
                typeof(INotificationHandler<>).MakeGenericType(notificacion),
                typeof(EscritorDeOutbox<>).MakeGenericType(evento));
        }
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

/// <summary>Al arrancar, programa el despacho del outbox cada minuto (mínimo de Hangfire con cron estándar).</summary>
internal sealed class RegistroDeTrabajosRecurrentes : IHostedService
{
    private readonly IRecurringJobManager _trabajos;

    public RegistroDeTrabajosRecurrentes(IRecurringJobManager trabajos) => _trabajos = trabajos;

    public Task StartAsync(CancellationToken ct)
    {
        _trabajos.AddOrUpdate<TrabajoDespacharOutbox>(TrabajoDespacharOutbox.Id, t => t.Ejecutar(), Cron.Minutely());
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
