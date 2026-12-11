using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Ascenso.Desembolsos.Infrastructure.Mensajeria;

public static class MensajeriaExtensions
{
    public const string ClaveDestinoDeEventos = "DESEMBOLSOS_EVENTOS_DESTINO_URL";
    public const string ClaveHangfireHabilitado = "Hangfire:Habilitado";

    public static IServiceCollection AgregarMensajeria(
        this IServiceCollection services, IConfiguration configuracion, string cadenaDeConexion)
    {
        services.AddSingleton<DespachadorDeOutbox>();
        services.AddTransient<TrabajoDespacharOutbox>();
        services.AddScoped<INotificadorDeIncidenciasAlBecario, NotificadorDeIncidenciasEnLog>();
        services.AddScoped<IManejadorDeOutbox, ManejadorOutboxDeIncidenciaDePago>();

        var destinos = PublicadorDeIntegracionHttp.DestinosDesde(
            configuracion[PublicadorDeIntegracionHttp.ClaveDestinos],
            configuracion[ClaveDestinoDeEventos]);
        if (destinos.Count == 0)
        {
            services.AddScoped<IPublicadorDeIntegracion, PublicadorDeIntegracionEnLog>();
        }
        else
        {
            services.AddHttpClient(nameof(PublicadorDeIntegracionHttp));
            services.AddScoped<IPublicadorDeIntegracion>(sp =>
                new PublicadorDeIntegracionHttp(
                    sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(PublicadorDeIntegracionHttp)),
                    destinos));
        }

        if (!configuracion.GetValue<bool>(ClaveHangfireHabilitado))
            return services;

        services.AddHangfire(h => h
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(
                o => o.UseNpgsqlConnection(cadenaDeConexion),
                new PostgreSqlStorageOptions { SchemaName = "hangfire_desembolsos" }));
        services.AddHangfireServer();
        services.AddHostedService<RegistroDeTrabajosRecurrentes>();
        return services;
    }
}

internal sealed class RegistroDeTrabajosRecurrentes : IHostedService
{
    private readonly IRecurringJobManager _trabajos;

    public RegistroDeTrabajosRecurrentes(IRecurringJobManager trabajos) => _trabajos = trabajos;

    public Task StartAsync(CancellationToken ct)
    {
        _trabajos.AddOrUpdate<TrabajoDeSuspensionesPendientes>("desembolsos-suspensiones-pendientes",
            t => t.Ejecutar(CancellationToken.None), Cron.Minutely());
        _trabajos.AddOrUpdate<TrabajoDespacharOutbox>(
            TrabajoDespacharOutbox.Id, t => t.Ejecutar(), Cron.Minutely());
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
