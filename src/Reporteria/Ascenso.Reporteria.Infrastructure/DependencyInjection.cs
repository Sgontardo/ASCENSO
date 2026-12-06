using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Application.Bitacora;
using Ascenso.Reporteria.Infrastructure.Bitacora;
using Ascenso.Reporteria.Infrastructure.Contexto;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Ascenso.Reporteria.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Clave que habilita el servidor de Hangfire y los trabajos recurrentes.</summary>
    public const string ClaveHangfireHabilitado = "Hangfire:Habilitado";

    /// <summary>
    /// Registra los adaptadores del servicio: PostgreSQL (EF Core), unidad de trabajo con bitácora y outbox,
    /// inbox de eventos recibidos, despachador del outbox (Hangfire), contexto de ejecución y reloj.
    /// </summary>
    public static IServiceCollection AgregarInfraestructura(this IServiceCollection services, IConfiguration configuracion)
    {
        var cadena = CadenaDeConexion.Desde(configuracion);

        services.AddDbContext<ReporteriaDbContext>(opciones => opciones
            .UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__historial_migraciones", ReporteriaDbContext.Esquema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
        services.AddScoped<BandejaDeEventosRecibidos>();

        services.AddScoped<ContextoDeEjecucion>();
        services.AddScoped<IUsuarioActual>(sp => sp.GetRequiredService<ContextoDeEjecucion>());
        services.AddScoped<ICorrelacion>(sp => sp.GetRequiredService<ContextoDeEjecucion>());
        services.AddSingleton<IReloj, RelojDelSistema>();
        services.AddSingleton<SerializadorDeEventos>();

        AgregarBitacora(services);
        AgregarMensajeria(services, configuracion, cadena);

        return services;
    }

    /// <summary>Bitácora de auditoría consolidada (HU-70): cadena sellada, consolidación y verificación diaria.</summary>
    private static void AgregarBitacora(IServiceCollection services)
    {
        services.AddScoped<CadenaDeBitacora>();
        services.AddScoped<ICadenaDeBitacora>(sp => sp.GetRequiredService<CadenaDeBitacora>());
        services.AddScoped<ILecturaDeLaCadena>(sp => sp.GetRequiredService<CadenaDeBitacora>());
        services.AddScoped<IAvisosDeIntegracion, AvisosDeIntegracionPorOutbox>();
        services.AddScoped<IManejadorDeEventoRecibido, ConsolidarAlRecibirRegistroDeBitacora>();
        services.AddSingleton<TrabajoVerificarIntegridadDeLaBitacora>();
    }

    private static void AgregarMensajeria(IServiceCollection services, IConfiguration configuracion, string cadena)
    {
        services.AddSingleton<DespachadorDeOutbox>();
        services.AddTransient<TrabajoDespacharOutbox>();
        services.AddSingleton<ProcesadorDeEventosRecibidos>();
        services.AddTransient<TrabajoProcesarEventosRecibidos>();

        var destinos = PublicadorDeIntegracionHttp.DestinosDesde(configuracion);
        if (destinos.Count == 0)
            services.AddScoped<IPublicadorDeIntegracion, PublicadorDeIntegracionEnLog>();
        else
        {
            services.AddHttpClient();
            services.AddScoped<IPublicadorDeIntegracion>(proveedor =>
                new PublicadorDeIntegracionHttp(
                    proveedor.GetRequiredService<IHttpClientFactory>().CreateClient(), destinos));
        }

        if (!configuracion.GetValue<bool>(ClaveHangfireHabilitado))
            return;

        services.AddHangfire(hangfire => hangfire
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(
                opciones => opciones.UseNpgsqlConnection(cadena),
                new PostgreSqlStorageOptions { SchemaName = "hangfire_reporteria" }));
        services.AddHangfireServer();
        services.AddHostedService<RegistroDeTrabajosRecurrentes>();
    }
}

/// <summary>
/// Al arrancar, programa los trabajos recurrentes del servicio: outbox y bandeja de entrada cada minuto, y la
/// verificación diaria de la bitácora en la hora de la Fundación.
/// </summary>
internal sealed class RegistroDeTrabajosRecurrentes : IHostedService
{
    public const string ClaveZonaHoraria = "Fundacion:ZonaHoraria";

    private readonly IRecurringJobManager _trabajos;
    private readonly IConfiguration _configuracion;

    public RegistroDeTrabajosRecurrentes(IRecurringJobManager trabajos, IConfiguration configuracion)
    {
        _trabajos = trabajos;
        _configuracion = configuracion;
    }

    public Task StartAsync(CancellationToken ct)
    {
        _trabajos.AddOrUpdate<TrabajoDespacharOutbox>(TrabajoDespacharOutbox.Id, t => t.Ejecutar(), Cron.Minutely());
        _trabajos.AddOrUpdate<TrabajoProcesarEventosRecibidos>(
            TrabajoProcesarEventosRecibidos.Id, t => t.Ejecutar(), Cron.Minutely());
        _trabajos.AddOrUpdate<TrabajoVerificarIntegridadDeLaBitacora>(TrabajoVerificarIntegridadDeLaBitacora.Id,
            t => t.Ejecutar(),
            _configuracion[TrabajoVerificarIntegridadDeLaBitacora.ClaveCron] is { Length: > 0 } cron
                ? cron : TrabajoVerificarIntegridadDeLaBitacora.CronPorDefecto,
            new RecurringJobOptions { TimeZone = ZonaDeLaFundacion() });
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;

    private TimeZoneInfo ZonaDeLaFundacion()
    {
        var id = _configuracion[ClaveZonaHoraria] is { Length: > 0 } zona ? zona : "America/Caracas";
        return TimeZoneInfo.TryFindSystemTimeZoneById(id, out var encontrada) ? encontrada : TimeZoneInfo.Utc;
    }
}
