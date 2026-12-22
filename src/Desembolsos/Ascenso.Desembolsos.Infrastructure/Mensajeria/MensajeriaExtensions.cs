using Hangfire;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Infrastructure.Integracion;
using Ascenso.Desembolsos.Infrastructure.Revisiones;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Hangfire.PostgreSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ascenso.Desembolsos.Infrastructure.Mensajeria;

public static class MensajeriaExtensions
{
    public const string ClaveDestinoDeEventos = "DESEMBOLSOS_EVENTOS_DESTINO_URL";
    public const string ClaveHangfireHabilitado = "Hangfire:Habilitado";

    public static IServiceCollection AgregarMensajeria(
        this IServiceCollection services, IConfiguration configuracion, string cadenaDeConexion)
    {
        services.AddSingleton<DespachadorDeOutbox>();
        services.AddSingleton<IEntregasDeOutbox, EntregasDeOutboxRepository>();
        services.AddTransient<TrabajoDespacharOutbox>();
        services.AddTransient<TrabajoAlertarRevisionesDeSuspension>();
        services.AddScoped<INotificadorDeIncidenciasAlBecario, NotificadorDeIncidenciasEnLog>();
        services.AddScoped<IManejadorDeOutbox, ManejadorOutboxDeIncidenciaDePago>();
        services.AgregarProveedorDeTokenDeServicio(configuracion);

        var destinosConfigurados = PublicadorDeIntegracionHttp.DestinosDesde(
            configuracion[PublicadorDeIntegracionHttp.ClaveDestinos],
            configuracion[ClaveDestinoDeEventos]);
        var destinoProgramas = PublicadorParaProgramas.DestinoDesde(configuracion);
        var destinos = destinosConfigurados
            .Where(uri => destinoProgramas is null || !PublicadorParaProgramas.EsMismoDestino(uri, destinoProgramas))
            .ToArray();
        if (destinos.Length > 0)
            services.AddHttpClient(nameof(PublicadorDeIntegracionHttp), c => c.Timeout = TimeSpan.FromSeconds(15))
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
                .AddHttpMessageHandler(sp => new ManejadorTokenDeServicio(
                    sp.GetRequiredService<ProveedorDeTokenDeServicio>(),
                    configuracion,
                    "DESEMBOLSOS_EVENTOS_CLIENT_ID",
                    "DESEMBOLSOS_EVENTOS_CLIENT_SECRET"));
        if (destinoProgramas is not null)
            services.AddHttpClient(PublicadorParaProgramas.NombreCliente, http => http.Timeout = TimeSpan.FromSeconds(15))
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

        services.AddScoped<IPublicadorDeIntegracion>(sp =>
        {
            if (destinos.Length == 0 && destinoProgramas is null)
                return new PublicadorDeIntegracionEnLog(sp.GetRequiredService<ILogger<PublicadorDeIntegracionEnLog>>());

            var clientes = sp.GetRequiredService<IHttpClientFactory>();
            var entregas = sp.GetService<Persistencia.DesembolsosDbContext>() is not null
                ? sp.GetService<IEntregasDeOutbox>()
                : null;
            IPublicadorDeIntegracion general = destinos.Length == 0
                ? new PublicadorDeIntegracionEnLog(sp.GetRequiredService<ILogger<PublicadorDeIntegracionEnLog>>())
                : new PublicadorDeIntegracionHttp(
                    clientes.CreateClient(nameof(PublicadorDeIntegracionHttp)),
                    destinos,
                    entregas,
                    sp.GetService<IServiceScopeFactory>());
            return destinoProgramas is null ? general : new PublicadorParaProgramas(general, clientes, configuracion, destinoProgramas,
                    sp.GetRequiredService<ILogger<PublicadorParaProgramas>>(),
                    sp.GetService<Seguridad.ProveedorDeTokenDeServicio>(),
                    entregas);
        });

        if (!configuracion.LeerBooleano(ClaveHangfireHabilitado))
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
    private readonly ConfiguracionDeRevisiones _revisiones;

    public RegistroDeTrabajosRecurrentes(IRecurringJobManager trabajos, ConfiguracionDeRevisiones revisiones)
    {
        _trabajos = trabajos;
        _revisiones = revisiones;
    }

    public Task StartAsync(CancellationToken ct)
    {
        _trabajos.AddOrUpdate<ReportesFinancieros.GenerarReporteFinancieroJob>(
            "desembolsos-reportes-mantenimiento", j => j.Mantener(CancellationToken.None), "*/5 * * * *");
        _trabajos.AddOrUpdate<TrabajoDeSuspensionesPendientes>("desembolsos-suspensiones-pendientes",
            t => t.Ejecutar(CancellationToken.None), Cron.Minutely());
        _trabajos.AddOrUpdate<TrabajoDespacharOutbox>(
            TrabajoDespacharOutbox.Id, t => t.Ejecutar(CancellationToken.None), Cron.Minutely());
        _trabajos.AddOrUpdate<TrabajoAlertarRevisionesDeSuspension>("desembolsos-revisiones-de-suspension",
            t => t.Ejecutar(CancellationToken.None), _revisiones.Cron, new RecurringJobOptions { TimeZone = _revisiones.Zona });
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}

public sealed class TrabajoAlertarRevisionesDeSuspension(AlertarRevisionesDeSuspensionService servicio)
{
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    [AutomaticRetry(Attempts = 0)]
    public Task Ejecutar(CancellationToken ct) => servicio.Ejecutar(ct);
}
