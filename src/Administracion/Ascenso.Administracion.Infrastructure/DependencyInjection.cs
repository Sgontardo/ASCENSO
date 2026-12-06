using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Infrastructure.Contexto;
using Ascenso.Administracion.Infrastructure.Mensajeria;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Ascenso.Administracion.Infrastructure;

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

        services.AddDbContext<AdministracionDbContext>(opciones => opciones
            .UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__historial_migraciones", AdministracionDbContext.Esquema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
        services.AddScoped<BandejaDeEventosRecibidos>();

        services.AddScoped<ContextoDeEjecucion>();
        services.AddScoped<IUsuarioActual>(sp => sp.GetRequiredService<ContextoDeEjecucion>());
        services.AddScoped<ICorrelacion>(sp => sp.GetRequiredService<ContextoDeEjecucion>());
        services.AddSingleton<IReloj, RelojDelSistema>();
        services.AddSingleton<SerializadorDeEventos>();

        AgregarMensajeria(services, configuracion, cadena);

        return services;
    }

    private static void AgregarMensajeria(IServiceCollection services, IConfiguration configuracion, string cadena)
    {
        services.AddSingleton<DespachadorDeOutbox>();
        services.AddTransient<TrabajoDespacharOutbox>();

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
                new PostgreSqlStorageOptions { SchemaName = "hangfire_administracion" }));
        services.AddHangfireServer();
        services.AddHostedService<RegistroDeTrabajosRecurrentes>();
    }
}

/// <summary>Al arrancar, programa los trabajos recurrentes del servicio (el outbox cada minuto).</summary>
internal sealed class RegistroDeTrabajosRecurrentes : IHostedService
{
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
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
