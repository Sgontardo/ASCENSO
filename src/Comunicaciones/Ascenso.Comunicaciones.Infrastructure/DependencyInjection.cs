using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Consultas;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Infrastructure.Almacenamiento;
using Ascenso.Comunicaciones.Infrastructure.Autorizacion;
using Ascenso.Comunicaciones.Infrastructure.Consultas;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Infrastructure.Contexto;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Ascenso.Comunicaciones.Infrastructure.Notificaciones;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Infrastructure.Recordatorios;
using Ascenso.Comunicaciones.Infrastructure.Seguridad;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ascenso.Comunicaciones.Infrastructure;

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

        services.AddDbContext<ComunicacionesDbContext>(opciones => opciones
            .UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__historial_migraciones", ComunicacionesDbContext.Esquema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
        services.AddScoped<BandejaDeEventosRecibidos>();

        services.AddScoped<ContextoDeEjecucion>();
        services.AddScoped<IUsuarioActual>(sp => sp.GetRequiredService<ContextoDeEjecucion>());
        services.AddScoped<ICorrelacion>(sp => sp.GetRequiredService<ContextoDeEjecucion>());
        services.AddSingleton<IReloj, RelojDelSistema>();
        services.AddSingleton<SerializadorDeEventos>();

        services.AgregarProveedorDeTokenDeServicio(configuracion);
        AgregarAutorizacion(services, configuracion);
        AgregarNotificaciones(services, configuracion);
        AgregarRecordatorios(services);
        AgregarConsultas(services, configuracion);
        AgregarMensajeria(services, configuracion, cadena);

        return services;
    }

    /// <summary>
    /// Permisos, alcance y conflictos desde el servicio de autorización del Área 7 (HU-76 / HU-77). El modo
    /// simulado solo se permite en Development (Program.cs lo rechaza fuera de ese entorno).
    /// </summary>
    private static void AgregarAutorizacion(IServiceCollection services, IConfiguration configuracion)
    {
        if (configuracion.GetValue<bool>(AutorizacionSimulada.ClaveUsar))
        {
            services.AddSingleton<AutorizacionSimulada>();
            services.AddSingleton<IAutorizacion>(sp => sp.GetRequiredService<AutorizacionSimulada>());
            services.AddSingleton<IRegistroDeAccesosDenegados, RegistroDeAccesosDenegadosEnLog>();
        }
        else if (UrlDeAutorizacion(configuracion) is { } url)
        {
            services.AddHttpClient<IAutorizacion, AutorizacionHttp>(http => ConfigurarArea7(http, url))
                .AddHttpMessageHandler(sp => TokenDeAdministracion(sp, configuracion));
            // HU-77 (CA-77.4): las denegaciones que decide este servicio se informan al Área 7 para la bitácora.
            services.AddHttpClient<IRegistroDeAccesosDenegados, RegistroDeAccesosDenegadosHttp>(http => ConfigurarArea7(http, url))
                .AddHttpMessageHandler(sp => TokenDeAdministracion(sp, configuracion));
        }
        else
        {
            services.AddSingleton<IAutorizacion, AutorizacionNoDisponible>();
            services.AddSingleton<IRegistroDeAccesosDenegados, RegistroDeAccesosDenegadosEnLog>();
        }
    }

    private static void ConfigurarArea7(HttpClient http, string url)
    {
        http.BaseAddress = new Uri(url.TrimEnd('/') + "/");
        http.Timeout = TimeSpan.FromSeconds(5);
    }

    private static ManejadorTokenDeServicio TokenDeAdministracion(IServiceProvider sp, IConfiguration configuracion) =>
        new(sp.GetRequiredService<ProveedorDeTokenDeServicio>(), configuracion,
            ClaveClientIdAdministracion, ClaveClientSecretAdministracion, sp.GetRequiredService<IHostEnvironment>());

    private const string ClaveClientIdAdministracion = "COMUNICACIONES_ADMINISTRACION_CLIENT_ID";
    private const string ClaveClientSecretAdministracion = "COMUNICACIONES_ADMINISTRACION_CLIENT_SECRET";

    /// <summary>Notificaciones de hitos (HU-62): repositorio, lectura, directorio, canales y envío en segundo plano.</summary>
    private static void AgregarNotificaciones(IServiceCollection services, IConfiguration configuracion)
    {
        services.AddScoped<INotificacionesRepository, NotificacionesRepository>();
        services.AddScoped<ILecturaDeNotificaciones, LecturaDeNotificaciones>();
        services.AddSingleton<IPoliticaDeReintentos, PoliticaDeReintentos>();
        services.AddSingleton<ICanalesDelPrograma, CanalesDelProgramaDesdeConfiguracion>();
        services.AddSingleton<IEmisorEnTiempoReal, EmisorEnTiempoRealNulo>(); // la API lo reemplaza por SignalR
        services.AddScoped<IManejadorDeEventoRecibido, NotificarHitoAlRecibirEvento>();
        services.AddSingleton<TrabajoEnviarNotificaciones>();

        if (string.IsNullOrWhiteSpace(configuracion[CanalDeCorreoSmtp.ClaveHost]))
            services.AddSingleton<ICanalDeEnvio, CanalDeCorreoEnLog>();
        else
            services.AddSingleton<ICanalDeEnvio, CanalDeCorreoSmtp>();
        services.AddSingleton<ICanalDeEnvio, CanalDeSms>();

        if (string.IsNullOrWhiteSpace(configuracion[CanalSmsHttp.ClaveWebhook]))
            services.AddSingleton<ICanalSms, CanalSmsEnLog>();
        else
            services.AddHttpClient<ICanalSms, CanalSmsHttp>(http => http.Timeout = TimeSpan.FromSeconds(5));

        if (configuracion.GetValue<bool>(DirectorioDeDestinatariosSimulado.ClaveUsar))
        {
            services.AddSingleton<IDirectorioDeDestinatarios, DirectorioDeDestinatariosSimulado>();
        }
        else
        {
            var urlAdministracion = UrlDeAdministracion(configuracion);
            var urlPostulaciones = PrimeraUrl(configuracion["COMUNICACIONES_POSTULACIONES_URL"],
                configuracion["AREA1_POSTULACIONES_URL"]);
            var urlProgramas = PrimeraUrl(configuracion["COMUNICACIONES_PROGRAMAS_URL"],
                configuracion["AREA3_PROGRAMAS_URL"]);
            if (urlAdministracion is null && urlPostulaciones is null && urlProgramas is null)
            {
                services.AddSingleton<IDirectorioDeDestinatarios, DirectorioDeDestinatariosNoDisponible>();
                return;
            }
            if (urlAdministracion is not null)
                RegistrarClienteDeContacto(services, configuracion, DirectorioDeDestinatariosHttp.NombreCliente,
                    urlAdministracion, ClaveClientIdAdministracion, ClaveClientSecretAdministracion);
            if (urlPostulaciones is not null)
                RegistrarClienteDeContacto(services, configuracion, DirectorioDeDestinatariosHttp.NombreClientePostulaciones,
                    urlPostulaciones, "COMUNICACIONES_POSTULACIONES_CLIENT_ID", "COMUNICACIONES_POSTULACIONES_CLIENT_SECRET");
            if (urlProgramas is not null)
                RegistrarClienteDeContacto(services, configuracion, DirectorioDeDestinatariosHttp.NombreClienteProgramas,
                    urlProgramas, "COMUNICACIONES_PROGRAMAS_CLIENT_ID", "COMUNICACIONES_PROGRAMAS_CLIENT_SECRET");

            services.AddSingleton<IDirectorioDeDestinatarios>(sp =>
            {
                var fabrica = sp.GetRequiredService<IHttpClientFactory>();
                return new DirectorioDeDestinatariosHttp(
                    fabrica.CreateClient(DirectorioDeDestinatariosHttp.NombreCliente),
                    sp.GetRequiredService<IReloj>(), configuracion,
                    sp.GetRequiredService<ILogger<DirectorioDeDestinatariosHttp>>(),
                    urlPostulaciones is null ? null : fabrica.CreateClient(DirectorioDeDestinatariosHttp.NombreClientePostulaciones),
                    urlProgramas is null ? null : fabrica.CreateClient(DirectorioDeDestinatariosHttp.NombreClienteProgramas),
                    sp.GetRequiredService<IServiceScopeFactory>());
            });
        }
    }

    private static void RegistrarClienteDeContacto(IServiceCollection services, IConfiguration configuracion,
        string nombre, string url, string claveClientId, string claveClientSecret)
    {
        services.AddHttpClient(nombre, http =>
            {
                http.BaseAddress = new Uri(url.TrimEnd('/') + "/");
                http.Timeout = TimeSpan.FromSeconds(5);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler(sp => new ManejadorTokenDeServicio(
                sp.GetRequiredService<ProveedorDeTokenDeServicio>(), configuracion,
                claveClientId, claveClientSecret, sp.GetRequiredService<IHostEnvironment>()));
    }

    private static string? UrlDeAdministracion(IConfiguration configuracion) =>
        PrimeraUrl(configuracion[DirectorioDeDestinatariosHttp.ClaveUrl],
            configuracion[DirectorioDeDestinatariosHttp.ClaveUrlRespaldo]);

    private static string? UrlDeAutorizacion(IConfiguration configuracion) =>
        PrimeraUrl(configuracion[AutorizacionHttp.ClaveUrl],
            configuracion[AutorizacionHttp.ClaveUrlRespaldo]);

    private static string? PrimeraUrl(params string?[] urls) =>
        urls.FirstOrDefault(url => !string.IsNullOrWhiteSpace(url))?.Trim();

    /// <summary>Recordatorios antes del vencimiento (HU-63): plazos, política por programa y proceso diario.</summary>
    private static void AgregarRecordatorios(IServiceCollection services)
    {
        services.AddScoped<IPlazosRepository, PlazosRepository>();
        services.AddScoped<IPoliticasDeComunicacionRepository, PoliticasDeComunicacionRepository>();
        services.AddScoped<ILecturaDePlazos, LecturaDePlazos>();
        services.AddSingleton<IHorarioDeLaFundacion, HorarioDeLaFundacion>();
        services.AddScoped<IBecasVigentesParaPlazos, BecasVigentesParaPlazosEnBase>();
        services.AddScoped<IManejadorDeEventoRecibido, ProyeccionDeBecasParaPlazos>();
        services.AddScoped<IManejadorDeEventoRecibido, AplicarPlazosAlRecibirEvento>();
        services.AddSingleton<TrabajoEnviarRecordatoriosDelDia>();
        services.AddSingleton<TrabajoAvisosYRecordatoriosDelComite>();
    }

    /// <summary>Consultas a la Fundación (HU-65/66): agregado, proyecciones de expedientes y conflictos, adjuntos.</summary>
    private static void AgregarConsultas(IServiceCollection services, IConfiguration configuracion)
    {
        services.AddScoped<IConsultasRepository, ConsultasRepository>();
        services.AddScoped<ILecturaDeConsultas, LecturaDeConsultas>();
        services.AddScoped<IExpedientesConocidos, ExpedientesConocidosEnBase>();
        services.AddScoped<IConflictosConocidos, ConflictosConocidosEnBase>();
        services.AddScoped<IAdjuntosDeConsultas, AdjuntosDeConsultasEnAlmacen>();
        services.AddSingleton<IPoliticaDeAdjuntos, PoliticaDeAdjuntosDesdeConfiguracion>();
        services.AddScoped<IManejadorDeEventoRecibido, ProyeccionesDeConsultas>();
        services.AddSingleton<TrabajoConsultasSinRespuesta>();

        if (configuracion.GetValue<bool>("AlmacenDeArchivos:UsarSimulado"))
            services.AddSingleton<IAlmacenDeArchivos, AlmacenDeArchivosEnMemoria>();
        else if (string.IsNullOrWhiteSpace(configuracion["FIREBASE_STORAGE_BUCKET"])
                 || string.IsNullOrWhiteSpace(configuracion["FIREBASE_CREDENTIALS_PATH"]))
            services.AddSingleton<IAlmacenDeArchivos, AlmacenDeArchivosNoDisponible>();
        else
            services.AddSingleton<IAlmacenDeArchivos, AlmacenDeArchivosFirebase>();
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
            services.AddHttpClient(nameof(PublicadorDeIntegracionHttp), http => http.Timeout = TimeSpan.FromSeconds(15))
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
                .AddHttpMessageHandler(sp => new ManejadorTokenDeServicio(
                    sp.GetRequiredService<ProveedorDeTokenDeServicio>(), configuracion,
                    "COMUNICACIONES_EVENTOS_CLIENT_ID", "COMUNICACIONES_EVENTOS_CLIENT_SECRET",
                    sp.GetRequiredService<IHostEnvironment>()));
            services.AddScoped<IPublicadorDeIntegracion>(proveedor =>
                new PublicadorDeIntegracionHttp(
                    proveedor.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(PublicadorDeIntegracionHttp)), destinos));
        }

        if (!configuracion.GetValue<bool>(ClaveHangfireHabilitado))
            return;

        services.AddHangfire(hangfire => hangfire
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(
                opciones => opciones.UseNpgsqlConnection(cadena),
                new PostgreSqlStorageOptions { SchemaName = "hangfire_comunicaciones" }));
        services.AddHangfireServer(servidor => servidor.Queues = new[] { "default", TrabajoEnviarNotificaciones.Cola });
        services.AddHostedService<RegistroDeTrabajosRecurrentes>();
    }
}

/// <summary>
/// Al arrancar, programa los trabajos recurrentes del servicio: outbox, bandeja de entrada y envío de notificaciones
/// cada minuto, y los recordatorios del día.
/// </summary>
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
        _trabajos.AddOrUpdate<TrabajoProcesarEventosRecibidos>(
            TrabajoProcesarEventosRecibidos.Id, t => t.Ejecutar(), Cron.Minutely());
        _trabajos.AddOrUpdate<TrabajoEnviarNotificaciones>(
            TrabajoEnviarNotificaciones.Id, TrabajoEnviarNotificaciones.Cola, t => t.Ejecutar(), Cron.Minutely());

        // HU-63: los días de antelación se cuentan en la fecha de la Fundación, no en la del servidor.
        _trabajos.AddOrUpdate<TrabajoEnviarRecordatoriosDelDia>(TrabajoEnviarRecordatoriosDelDia.Id, t => t.Ejecutar(),
            _configuracion[TrabajoEnviarRecordatoriosDelDia.ClaveCron] is { Length: > 0 } cron ? cron : TrabajoEnviarRecordatoriosDelDia.CronPorDefecto,
            new RecurringJobOptions { TimeZone = HorarioDeLaFundacion.ZonaDesde(_configuracion) });

        // HU-64: el aviso agrupado espera a que se cierre el lote (1 minuto) y las antelaciones del comité son en horas.
        _trabajos.AddOrUpdate<TrabajoAvisosYRecordatoriosDelComite>(
            TrabajoAvisosYRecordatoriosDelComite.Id, t => t.Ejecutar(), Cron.Minutely());

        // HU-66 FA-1: consultas sin respuesta, cada hora.
        _trabajos.AddOrUpdate<TrabajoConsultasSinRespuesta>(
            TrabajoConsultasSinRespuesta.Id, t => t.Ejecutar(CancellationToken.None), Cron.Hourly());
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
