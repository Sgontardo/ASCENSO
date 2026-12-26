using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Application.Convocatorias;
using Ascenso.Postulaciones.Application.DobleBeneficio;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Application.Postulaciones;
using Ascenso.Postulaciones.Application.Postulantes.Consultas;
using Ascenso.Postulaciones.Infrastructure.Adaptadores;
using Ascenso.Postulaciones.Infrastructure.Contexto;
using Ascenso.Postulaciones.Infrastructure.Mensajeria;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Infrastructure.Trabajos;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Ascenso.Postulaciones.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Clave de configuración del destino HTTP de los eventos de integración.</summary>
    public const string ClaveDestinoDeEventos = "POSTULACIONES_EVENTOS_DESTINO_URL";

    /// <summary>Clave que habilita el servidor de Hangfire y el trabajo recurrente del outbox.</summary>
    public const string ClaveHangfireHabilitado = "Hangfire:Habilitado";

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        bool usarAdaptadoresSimulados = false,
        bool permitirClaveDeCifradoEfimera = false,
        bool usarAlmacenEnMemoria = false)
    {
        var connectionString = CadenaDeConexion.Desde(configuration);

        services.AddDbContext<PostulacionesDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                    npgsql.MigrationsHistoryTable("__ef_migrations_history", PostulacionesDbContext.Esquema))
                .UseSnakeCaseNamingConvention());

        services.AddSingleton<IReloj, RelojSistema>();
        services.AddSingleton<ICifradorDeDatos>(_ =>
            CifradorAesGcm.DesdeConfiguracion(configuration, permitirClaveDeCifradoEfimera));
        services.AddScoped<ContextoDeUsuario>();
        services.AddScoped<IContextoDeUsuario>(sp => sp.GetRequiredService<ContextoDeUsuario>());
        services.AddScoped<IRepositorioDePostulantes, RepositorioDePostulantes>();
        services.AddScoped<IBusquedaDePostulantes, BusquedaDePostulantes>();
        services.AddScoped<IConsultaUsoDePeriodo, ConsultaUsoDePeriodo>();
        services.AddHttpClient<Ascenso.Postulaciones.Application.Postulantes.Consultas.INombreDeCuentaPort, NombreDeCuentaHttp>(
                c => c.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler(sp => new AutenticacionDeServicio(
                sp.GetRequiredService<IHttpClientFactory>(), configuration, "ADMINISTRACION", opcional: true));
        services.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
        services.AddScoped<VerificadorDeDobleBeneficio>();
        services.AddScoped<IRegistroDeBitacora, RegistroDeBitacoraEf>();
        services.AddScoped<IRepositorioDeCiclos, RepositorioDeCiclos>();
        services.AddScoped<IPostulacionesPersistencia, PostulacionesPersistencia>();
        services.AddScoped<ISeguimientoDePostulaciones, SeguimientoDePostulaciones>();
        services.AddScoped<IResultadosExternos, ResultadosExternos>();
        services.AddSingleton(new EnlaceDeOferta(configuration["AREA3_OFERTAS_WEB_URL"]));
        services.AddScoped<IRepositorioDeDocumentos, RepositorioDeDocumentos>();
        services.AddScoped<VerificacionPersistencia>();
        services.AddScoped<IRepositorioDeVerificacion>(sp => sp.GetRequiredService<VerificacionPersistencia>());
        services.AddScoped<IConflictosDeInteres>(sp => sp.GetRequiredService<VerificacionPersistencia>());
        services.AddScoped<VerificarDocumentos>();
        services.AddScoped<AnulacionPersistencia>();
        services.AddScoped<IAnulacionNoElegible>(sp => sp.GetRequiredService<AnulacionPersistencia>());
        services.AddScoped<IEmisionDeRanking>(sp => sp.GetRequiredService<AnulacionPersistencia>());
        services.AddHttpClient(AutenticacionDeServicio.ClienteKeycloak)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddHttpClient<IRankingEmitido, EstadoDelRankingHttp>(http =>
            {
                if (Uri.TryCreate(configuration["AREA2_RANKING_URL"]?.TrimEnd('/') + "/", UriKind.Absolute, out var url)
                    && url.Scheme is "http" or "https")
                    http.BaseAddress = url;
                http.Timeout = TimeSpan.FromSeconds(5);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler(sp => new AutenticacionDeServicio(sp.GetRequiredService<IHttpClientFactory>(), configuration, "RANKING"));
        services.AddScoped<LimpiarArchivosHuerfanosJob>();
        var maximoMb = configuration.GetValue<int?>("POSTULACIONES_ARCHIVO_MAX_MB")
            ?? configuration.GetValue<int?>("Postulaciones:Archivos:TamanoMaximoMb") ?? 5;
        ArgumentOutOfRangeException.ThrowIfLessThan(maximoMb, 1);
        services.AddSingleton(new LimitesDeArchivos(maximoMb));
        var bucket = configuration["FIREBASE_STORAGE_BUCKET"];
        var credenciales = configuration["FIREBASE_CREDENTIALS_PATH"];
        if (!string.IsNullOrWhiteSpace(bucket) && !string.IsNullOrWhiteSpace(credenciales))
            services.AddSingleton<IAlmacenDeArchivos>(_ => new AlmacenFirebase(bucket, credenciales));
        else if (usarAdaptadoresSimulados || usarAlmacenEnMemoria)
            services.AddSingleton<IAlmacenDeArchivos, AlmacenEnMemoria>();
        else
            services.AddSingleton<IAlmacenDeArchivos, AlmacenSinConfiguracion>();
        services.AddScoped<IConsultaDeConvocatorias, ConsultaDeConvocatorias>();
        services.AddScoped<ICiclosLectura, LectorDeCiclos>();
        services.AddTransient<AbrirYCerrarCiclosJob>();
        services.AddScoped<IPersistenciaDeCierre, PersistenciaDeCierre>();
        services.AddScoped<IColaDeCierres, ColaDeCierresHangfire>();
        services.AddScoped<ProcesarCierreDeCiclo>();
        services.AddScoped<ProcesarCierreDeCicloJob>();
        services.AddScoped<IPersistenciaDeCompletitud, PersistenciaDeCompletitud>();
        services.AddScoped<IExpedientesDeEvaluacion, ExpedientesDeEvaluacion>();
        services.AddScoped<ResolverCompletitudVencidaJob>();

        services.AddHttpContextAccessor();
        AgregarAutorizacion(services, configuration, usarAdaptadoresSimulados);
        AgregarMensajeria(services, configuration, connectionString);

        if (usarAdaptadoresSimulados)
        {
            services.AddScoped<IConvenios, ConveniosSimuladoAdapter>();
            services.AddScoped<ICalendarioAcademico, CalendarioAcademicoSimuladoAdapter>();
            services.AddScoped<IProgramas, ProgramasSimuladoAdapter>();
            services.AddScoped<IHistorialDeBecas, HistorialDeBecasSimuladoAdapter>();
            services.AddScoped<IProgramasParaCiclos, ProgramasParaCiclosSimulado>();
            services.AddScoped<IPeriodosParaCiclos, PeriodosParaCiclosSimulado>();
        }
        else
        {
            var area7Url = configuration["AREA7_CALENDARIO_URL"];
            var calendario = string.IsNullOrWhiteSpace(area7Url) ? "http://localhost:5007" : area7Url.TrimEnd('/');

            services.AddHttpClient<IConvenios, ConveniosHttpAdapter>(c =>
                    c.BaseAddress = BaseDeProgramas(configuration["AREA3_PROGRAMAS_URL"]))
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
                .AddHttpMessageHandler(sp => new AutenticacionDeServicio(
                    sp.GetRequiredService<IHttpClientFactory>(), configuration));
            services.AddHttpClient<ICalendarioAcademico, CalendarioAcademicoHttpAdapter>(c =>
                c.BaseAddress = new Uri(calendario + "/"));
            services.AddHttpClient<IProgramasParaCiclos, ProgramasParaCiclosHttp>(c =>
                {
                    c.BaseAddress = BaseDeProgramas(configuration["AREA3_PROGRAMAS_URL"]);
                    c.Timeout = TimeSpan.FromSeconds(3);
                })
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
                .AddHttpMessageHandler(sp => new AutenticacionDeServicio(
                    sp.GetRequiredService<IHttpClientFactory>(), configuration));
            services.AddHttpClient<IPeriodosParaCiclos, PeriodosParaCiclosHttp>(c =>
            {
                c.BaseAddress = new Uri(calendario + "/");
                c.Timeout = TimeSpan.FromSeconds(3);
            });
            services.AddHttpClient("ProgramasDobleBeneficio", c =>
                {
                    c.BaseAddress = BaseDeProgramas(configuration["AREA3_PROGRAMAS_URL"]);
                    c.Timeout = TimeSpan.FromSeconds(3);
                })
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
                .AddHttpMessageHandler(sp => new AutenticacionDeServicio(
                    sp.GetRequiredService<IHttpClientFactory>(), configuration))
                .AddTypedClient<IProgramas, ProgramasHttpAdapter>()
                .AddTypedClient<IHistorialDeBecas, HistorialDeBecasHttpAdapter>();
        }

        return services;
    }

    private static Uri BaseDeProgramas(string? url)
    {
        var baseUrl = new UriBuilder(string.IsNullOrWhiteSpace(url) ? "http://localhost:5003" : url);
        var ruta = baseUrl.Path.TrimEnd('/');
        if (ruta.EndsWith("/api", StringComparison.Ordinal))
            ruta += "/programas";
        else if (!ruta.EndsWith("/api/programas", StringComparison.Ordinal))
            ruta += "/api/programas";

        baseUrl.Path = ruta + "/";
        return baseUrl.Uri;
    }

    private static void AgregarAutorizacion(
        IServiceCollection services, IConfiguration configuration, bool usarAdaptadoresSimulados)
    {
        if (usarAdaptadoresSimulados)
        {
            services.AddSingleton<AutorizacionSimulada>();
            services.AddSingleton<IAutorizacion>(sp => sp.GetRequiredService<AutorizacionSimulada>());
            return;
        }

        var url = configuration[AutorizacionHttp.ClaveUrl]?.Trim();
        if (Uri.TryCreate(url, UriKind.Absolute, out var baseUri)
            && (baseUri.Scheme == Uri.UriSchemeHttp || baseUri.Scheme == Uri.UriSchemeHttps))
        {
            services.AddHttpClient<IAutorizacion, AutorizacionHttp>(http =>
                {
                    http.BaseAddress = new Uri(baseUri.AbsoluteUri.TrimEnd('/') + "/");
                    http.Timeout = TimeSpan.FromSeconds(5);
                })
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
                .AddHttpMessageHandler(sp => new AutenticacionDeServicio(
                    sp.GetRequiredService<IHttpClientFactory>(), configuration, "ADMINISTRACION", opcional: true));
            return;
        }

        services.AddSingleton<IAutorizacion, AutorizacionNoDisponible>();
    }

    private static void AgregarMensajeria(
        IServiceCollection services,
        IConfiguration configuration,
        string connectionString)
    {
        services.AddSingleton<DespachadorDeOutbox>();
        services.AddTransient<TrabajoDespacharOutbox>();

        var destinos = PublicadorDeIntegracionHttp.DestinosDesde(
            configuration[PublicadorDeIntegracionHttp.ClaveDestinos],
            configuration[ClaveDestinoDeEventos]);
        Uri? destinoDeBitacora = Uri.TryCreate(
            configuration[PublicadorDeIntegracionHttp.ClaveDestinoDeBitacora]?.Trim(),
            UriKind.Absolute, out var bitacoraUri)
            && (bitacoraUri.Scheme == Uri.UriSchemeHttp || bitacoraUri.Scheme == Uri.UriSchemeHttps)
            && string.IsNullOrEmpty(bitacoraUri.UserInfo)
            ? bitacoraUri
            : null;

        if (destinos.Count == 0)
        {
            services.AddScoped<IPublicadorDeIntegracion, PublicadorDeIntegracionEnLog>();
        }
        else
        {
            services.AddHttpClient(nameof(PublicadorDeIntegracionHttp), http => http.Timeout = TimeSpan.FromSeconds(15))
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
                .AddHttpMessageHandler(sp => new AutenticacionDeServicio(
                    sp.GetRequiredService<IHttpClientFactory>(), configuration, "EVENTOS", opcional: true));
            services.AddScoped<IPublicadorDeIntegracion>(sp => new PublicadorDeIntegracionHttp(
                sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(PublicadorDeIntegracionHttp)),
                destinos,
                sp.GetService<IServiceScopeFactory>(),
                destinoDeBitacora));
        }

        if (!configuration.GetValue<bool>(ClaveHangfireHabilitado))
            return;

        services.AddHangfire(hangfire => hangfire
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(
                opciones => opciones.UseNpgsqlConnection(connectionString),
                new PostgreSqlStorageOptions { SchemaName = "hangfire_postulaciones" }));
        services.AddHangfireServer();
        services.AddHostedService<RegistroDeTrabajosRecurrentes>();
    }
}

/// <summary>Al arrancar, programa el despacho del outbox cada minuto (mínimo de Hangfire con cron estándar).</summary>
internal sealed class RegistroDeTrabajosRecurrentes(IRecurringJobManager trabajos) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        trabajos.AddOrUpdate<TrabajoDespacharOutbox>(
            TrabajoDespacharOutbox.Id, t => t.Ejecutar(), Cron.Minutely());
        trabajos.AddOrUpdate<AbrirYCerrarCiclosJob>(
            AbrirYCerrarCiclosJob.Id, t => t.EjecutarAsync(CancellationToken.None), Cron.Minutely());
        trabajos.AddOrUpdate<LimpiarArchivosHuerfanosJob>(
            LimpiarArchivosHuerfanosJob.Id, t => t.EjecutarAsync(CancellationToken.None), Cron.Daily());
        trabajos.AddOrUpdate<ResolverCompletitudVencidaJob>(
            ResolverCompletitudVencidaJob.Id, t => t.EjecutarAsync(CancellationToken.None), Cron.Minutely());
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
