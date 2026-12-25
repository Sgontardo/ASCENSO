using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Application.Bitacora;
using Ascenso.Reporteria.Application.Consentimientos;
using Ascenso.Reporteria.Infrastructure.Almacenamiento;
using Ascenso.Reporteria.Infrastructure.Becas;
using Ascenso.Reporteria.Application.Exportaciones;
using Ascenso.Reporteria.Infrastructure.AuditoriaExterna;
using Ascenso.Reporteria.Infrastructure.Autorizacion;
using Ascenso.Reporteria.Infrastructure.Bitacora;
using Ascenso.Reporteria.Infrastructure.Contexto;
using Ascenso.Reporteria.Application.Impacto;
using Ascenso.Reporteria.Infrastructure.Impacto;
using Ascenso.Reporteria.Application.Indicadores;
using Ascenso.Reporteria.Infrastructure.Indicadores;
using Ascenso.Reporteria.Application.Institucional;
using Ascenso.Reporteria.Infrastructure.Institucional;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Ascenso.Reporteria.Infrastructure.Seguridad;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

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
        services.AddScoped<IBecarioDelToken>(sp => sp.GetRequiredService<ContextoDeEjecucion>());
        services.AddSingleton<IReloj, RelojDelSistema>();
        services.AddSingleton<SerializadorDeEventos>();

        services.AgregarProveedorDeTokenDeServicio(configuracion);
        AgregarAlmacenDeArchivos(services, configuracion);
        AgregarAutorizacion(services, configuracion);
        AgregarBitacora(services);
        AgregarExportacionParaAuditoria(services, configuracion);
        AgregarConsentimientos(services);
        AgregarImpacto(services, configuracion);
        AgregarInstitucional(services);
        AgregarMensajeria(services, configuracion, cadena);

        return services;
    }

    /// <summary>
    /// Almacén externo de archivos (Firebase Storage): memoria solo con <c>AlmacenDeArchivos:UsarSimulado</c> en
    /// Development; sin configuración completa queda fail-closed (HTTP 503).
    /// </summary>
    private static void AgregarAlmacenDeArchivos(IServiceCollection services, IConfiguration configuracion)
    {
        if (configuracion.GetValue<bool>("AlmacenDeArchivos:UsarSimulado"))
            services.AddSingleton<IAlmacenDeArchivos, AlmacenDeArchivosEnMemoria>();
        else if (string.IsNullOrWhiteSpace(configuracion["FIREBASE_STORAGE_BUCKET"])
                 || string.IsNullOrWhiteSpace(configuracion["FIREBASE_CREDENTIALS_PATH"]))
            services.AddSingleton<IAlmacenDeArchivos, AlmacenDeArchivosNoDisponible>();
        else
            services.AddSingleton<IAlmacenDeArchivos, AlmacenDeArchivosFirebase>();
    }

    /// <summary>Permisos y alcance desde el servicio de autorización del Área 7 (HU-77).</summary>
    private static void AgregarAutorizacion(IServiceCollection services, IConfiguration configuracion)
    {
        if (configuracion.GetValue<bool>(AutorizacionSimulada.ClaveUsar))
        {
            services.AddSingleton<AutorizacionSimulada>();
            services.AddSingleton<IAutorizacion>(sp => sp.GetRequiredService<AutorizacionSimulada>());
            services.AddSingleton<IRegistroDeAccesosDenegados, RegistroDeAccesosDenegadosEnLog>();
        }
        else if (configuracion[AutorizacionHttp.ClaveUrl] is { Length: > 0 } url)
        {
            services.AddHttpClient<IAutorizacion, AutorizacionHttp>(http => ConfigurarArea7(http, url))
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
                .AddHttpMessageHandler(sp => TokenDeAdministracion(sp, configuracion));
            // HU-77 (CA-77.4): las denegaciones que decide este servicio se informan al Área 7 para la bitácora.
            services.AddHttpClient<IRegistroDeAccesosDenegados, RegistroDeAccesosDenegadosHttp>(http => ConfigurarArea7(http, url))
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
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

    private const string ClaveClientIdAdministracion = "REPORTERIA_ADMINISTRACION_CLIENT_ID";
    private const string ClaveClientSecretAdministracion = "REPORTERIA_ADMINISTRACION_CLIENT_SECRET";
    private const string ClaveClientIdAuditoria = "REPORTERIA_AUDITORIA_CLIENT_ID";
    private const string ClaveClientSecretAuditoria = "REPORTERIA_AUDITORIA_CLIENT_SECRET";

    /// <summary>Bitácora de auditoría consolidada (HU-70): cadena sellada, consolidación y verificación diaria.</summary>
    private static void AgregarBitacora(IServiceCollection services)
    {
        services.AddScoped<CadenaDeBitacora>();
        services.AddScoped<ICadenaDeBitacora>(sp => sp.GetRequiredService<CadenaDeBitacora>());
        services.AddScoped<ILecturaDeLaCadena>(sp => sp.GetRequiredService<CadenaDeBitacora>());
        services.AddScoped<IAvisosDeIntegracion, AvisosDeIntegracionPorOutbox>();
        services.AddScoped<IManejadorDeEventoRecibido, ConsolidarAlRecibirRegistroDeBitacora>();
        services.AddSingleton<TrabajoVerificarIntegridadDeLaBitacora>();

        // Consulta y exportación (HU-71).
        services.AddScoped<ILecturaDeBitacora, LecturaDeBitacora>();
        services.AddScoped<ILecturaDeLineaDeTiempoDeBeca, LecturaDeLineaDeTiempoDeBeca>();
        services.AddSingleton<IExportadorDeBitacora, ExportadorDeBitacora>();
    }

    /// <summary>
    /// Exportación para auditoría externa (HU-72): proyecciones de los eventos financieros, generación en segundo plano
    /// y paquete guardado hasta que vence su enlace.
    /// </summary>
    private static void AgregarExportacionParaAuditoria(IServiceCollection services, IConfiguration configuracion)
    {
        services.AddScoped<IManejadorDeEventoRecibido, ProyeccionesDeAuditoria>();
        services.AddScoped<IExportacionesRepository, ExportacionesRepository>();
        services.AddScoped<IDatosDeAuditoria, DatosDeAuditoriaEnBase>();
        services.AddScoped<IAlmacenDePaquetes, AlmacenDePaquetesEnAlmacen>();
        services.AddSingleton<IGeneradorDePaqueteDeAuditoria, GeneradorDePaqueteZip>();
        services.AddSingleton<IPoliticaDeExportacion, PoliticaDeExportacionDesdeConfiguracion>();
        services.AddSingleton<TrabajoGenerarPaquetesDeAuditoria>();

        if (configuracion.GetValue<bool>(CalendarioAcademicoSimulado.ClaveUsar))
            services.AddSingleton<ICalendarioAcademico, CalendarioAcademicoSimulado>();
        else if (configuracion[CalendarioAcademicoHttp.ClaveUrl] is { Length: > 0 } url)
            services.AddHttpClient<ICalendarioAcademico, CalendarioAcademicoHttp>(http =>
            {
                http.BaseAddress = new Uri(url.TrimEnd('/') + "/");
                http.Timeout = TimeSpan.FromSeconds(5);
            });
        else
            services.AddSingleton<ICalendarioAcademico, CalendarioAcademicoNoDisponible>();

        if (configuracion.GetValue<bool>(RecuperadorDeDocumentosSimulado.ClaveUsar))
        {
            services.AddSingleton<RecuperadorDeDocumentosSimulado>();
            services.AddSingleton<IRecuperadorDeDocumentos>(sp => sp.GetRequiredService<RecuperadorDeDocumentosSimulado>());
        }
        else if (RecuperadorDeDocumentosHttp.TieneAlgunaUrlValida(configuracion))
        {
            services.AddHttpClient(RecuperadorDeDocumentosHttp.NombreCliente, http => http.Timeout = TimeSpan.FromSeconds(10))
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
                .AddHttpMessageHandler(sp => new ManejadorTokenDeServicio(
                    sp.GetRequiredService<ProveedorDeTokenDeServicio>(), configuracion,
                    ClaveClientIdAuditoria, ClaveClientSecretAuditoria,
                    sp.GetRequiredService<IHostEnvironment>()));
            services.AddSingleton<IRecuperadorDeDocumentos>(sp => new RecuperadorDeDocumentosHttp(
                sp.GetRequiredService<IHttpClientFactory>().CreateClient(RecuperadorDeDocumentosHttp.NombreCliente),
                configuracion, sp.GetRequiredService<ILogger<RecuperadorDeDocumentosHttp>>()));
        }
        else
            services.AddSingleton<IRecuperadorDeDocumentos, RecuperadorDeDocumentosNoDisponible>();
    }

    /// <summary>Consentimiento de presentación al donante (HU-67) y las proyecciones de becas, becarios y donantes.</summary>
    private static void AgregarConsentimientos(IServiceCollection services)
    {
        services.AddScoped<IManejadorDeEventoRecibido, ProyeccionesDeBecas>();
        services.AddScoped<IConsentimientosRepository, ConsentimientosRepository>();
        services.AddScoped<IBecasDeReporteria, BecasDeReporteriaEnBase>();
    }

    /// <summary>Reporte de impacto para donantes (HU-68): proyecciones, PDF, enlaces, contacto del donante y programaciones.</summary>
    private static void AgregarImpacto(IServiceCollection services, IConfiguration configuracion)
    {
        services.AddScoped<IManejadorDeEventoRecibido, ProyeccionesDeImpacto>();
        services.AddScoped<IReportesDeImpactoRepository, ReportesDeImpactoRepository>();
        services.AddScoped<IProgramacionesDeImpactoRepository, ProgramacionesDeImpactoRepository>();
        services.AddScoped<IDatosDeImpacto, DatosDeImpactoEnBase>();
        services.AddScoped<IArchivosDeImpacto, ArchivosDeImpactoEnAlmacen>();
        services.AddSingleton<IPoliticaDeImpacto, PoliticaDeImpactoDesdeConfiguracion>();
        services.AddSingleton<IGeneradorDePdfDeImpacto, GeneradorDePdfDeImpacto>();
        services.AddSingleton<TrabajoReportesDeImpactoProgramados>();

        if (configuracion.GetValue<bool>(ContactoDeDonantesSimulado.ClaveUsar))
        {
            services.AddSingleton<ContactoDeDonantesSimulado>();
            services.AddSingleton<IContactoDeDonantes>(sp => sp.GetRequiredService<ContactoDeDonantesSimulado>());
        }
        else if (configuracion[ContactoDeDonantesHttp.ClaveUrl] is { Length: > 0 } url)
            services.AddHttpClient<IContactoDeDonantes, ContactoDeDonantesHttp>(http =>
            {
                http.BaseAddress = new Uri(url.TrimEnd('/') + "/");
                http.Timeout = TimeSpan.FromSeconds(5);
            });
        else
            services.AddScoped<IContactoDeDonantes, ContactoDeDonantesNoDisponible>();
    }

    /// <summary>Consolidado institucional (HU-69): proyección de postulaciones, consulta y exportaciones.</summary>
    private static void AgregarInstitucional(IServiceCollection services)
    {
        services.AddScoped<IManejadorDeEventoRecibido, ProyeccionesInstitucionales>();
        services.AddScoped<IConsultaInstitucional, ConsultaInstitucionalEnBase>();
        services.AddScoped<IExportacionesDeReporteRepository, ExportacionesDeReporteRepository>();
        services.AddScoped<IArchivosInstitucionales, ArchivosInstitucionalesEnAlmacen>();
        services.AddSingleton<IGeneradorDeArchivoInstitucional, GeneradorDeArchivoInstitucional>();
        services.AddSingleton<TrabajoExportacionesInstitucionales>();

        // HU-80 · panel de indicadores sobre el mismo modelo de lectura.
        services.AddScoped<IManejadorDeEventoRecibido, ProyeccionesDeRiesgo>();
        services.AddScoped<IConsultaDelPanel, ConsultaDelPanelEnBase>();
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
                    "REPORTERIA_EVENTOS_CLIENT_ID", "REPORTERIA_EVENTOS_CLIENT_SECRET",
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
        _trabajos.AddOrUpdate<TrabajoGenerarPaquetesDeAuditoria>(
            TrabajoGenerarPaquetesDeAuditoria.Id, t => t.Ejecutar(CancellationToken.None), Cron.Minutely());
        _trabajos.AddOrUpdate<TrabajoReportesDeImpactoProgramados>(
            TrabajoReportesDeImpactoProgramados.Id, t => t.Ejecutar(CancellationToken.None), Cron.Minutely());
        _trabajos.AddOrUpdate<TrabajoExportacionesInstitucionales>(
            TrabajoExportacionesInstitucionales.Id, t => t.Ejecutar(CancellationToken.None), Cron.Minutely());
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
