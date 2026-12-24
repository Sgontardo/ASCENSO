using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Infrastructure.Autorizacion;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Infrastructure.Calendario;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.GestionDeBecas.Infrastructure;

public static class DependencyInjection
{
    public const string EsquemaHangfire = "hangfire_gestion_becas";

    public static IServiceCollection AddGestionDeBecasInfrastructure(
        this IServiceCollection services,
        IConfiguration configuracion)
    {
        services.RemoveAll<OpcionesDeGestionDeBecas>();
        services.AddSingleton(sp =>
        {
            var cfg = sp.GetRequiredService<IConfiguration>();
            var moneda = cfg["GestionDeBecas:MonedaPorDefecto"];
            return string.IsNullOrWhiteSpace(moneda)
                ? new OpcionesDeGestionDeBecas()
                : new OpcionesDeGestionDeBecas { MonedaPorDefecto = moneda.Trim().ToUpperInvariant() };
        });

        services.AddDbContext<GestionDeBecasDbContext>((sp, options) =>
        {
            var cfg = sp.GetRequiredService<IConfiguration>();
            options.UseNpgsql(CadenaDeConexion.Resolver(cfg)).UseSnakeCaseNamingConvention();
        });

        services.AddScoped<Application.Seguimiento.IIncumplimientos, IncumplimientosQueries>();
        services.AddHttpClient<IAccesoRenovaciones, AccesoARenovacionesHttp>(http =>
        {
            if (Uri.TryCreate(configuracion["AREA7_AUTORIZACION_URL"], UriKind.Absolute, out var url))
                http.BaseAddress = url;
            http.Timeout = TimeSpan.FromSeconds(5);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler(sp => new Seguridad.ManejadorDeTokenDeServicio(
                sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<IConfiguration>()));
        services.AddHttpClient<Application.Pausas.IAccesoAPausas, AccesoAPausasHttp>(http =>
        {
            if (Uri.TryCreate(configuracion["AREA7_AUTORIZACION_URL"], UriKind.Absolute, out var url))
                http.BaseAddress = url;
            http.Timeout = TimeSpan.FromSeconds(5);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler(sp => new Seguridad.ManejadorDeTokenDeServicio(
                sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<IConfiguration>()));
        services.AddScoped<Application.Pausas.IConsultasDePausa, ConsultasDePausa>();
        services.AddSingleton<ClienteFirebaseAlmacen>();
        services.AddScoped<Application.Pausas.ILectorDeJustificante, AlmacenDeArchivos>();
        services.AddScoped<Application.Pausas.ProcesarInicioDePausas>();
        services.AddScoped<Mensajeria.ProcesoDeInicioDePausas>();
        services.AddScoped<ILecturaRenovaciones, LecturaRenovaciones>();
        services.AddScoped<Renovaciones.RecuperarLiberacionesDeRenovacion>();
        services.AddScoped<ILiberarRenovacion>(sp => sp.GetRequiredService<Renovaciones.RecuperarLiberacionesDeRenovacion>());
        services.AddHttpClient<Application.Seguimiento.IAccesoConsecuencias, ConflictosDeInteresHttp>(http =>
        {
            if (Uri.TryCreate(configuracion["AREA7_AUTORIZACION_URL"], UriKind.Absolute, out var url))
                http.BaseAddress = url;
            http.Timeout = TimeSpan.FromSeconds(5);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler(sp => new Seguridad.ManejadorDeTokenDeServicio(
                sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<IConfiguration>()));
        services.AddScoped<Application.Seguimiento.IConsecuencias, Consecuencias>();
        services.TryAddSingleton<IReloj, RelojDelSistema>();
        services.AddSingleton(_ =>
        {
            var zonaId = configuracion["Fundacion:ZonaHoraria"];
            return TimeZoneInfo.FindSystemTimeZoneById(string.IsNullOrWhiteSpace(zonaId) ? "America/Caracas" : zonaId);
        });
        services.AddHttpClient<IAutorizacionDeSuspension, AutorizacionDeSuspensionHttp>(http =>
        {
            if (Uri.TryCreate(configuracion["AREA7_AUTORIZACION_URL"], UriKind.Absolute, out var url))
                http.BaseAddress = url;
            http.Timeout = TimeSpan.FromSeconds(5);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler(sp => new Seguridad.ManejadorDeTokenDeServicio(
                sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<IConfiguration>()));
        services.AddHttpClient<IAutorizacionDeRevocacion, AutorizacionDeRevocacionHttp>(http =>
        {
            if (Uri.TryCreate(configuracion["AREA7_AUTORIZACION_URL"], UriKind.Absolute, out var url))
                http.BaseAddress = url;
            http.Timeout = TimeSpan.FromSeconds(5);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler(sp => new Seguridad.ManejadorDeTokenDeServicio(
                sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<IConfiguration>()));
        services.AddScoped<Application.Periodos.IConsultaUsoDePeriodo, ConsultaUsoDePeriodo>();
        services.AddHttpClient<IServicioOtp, Seguridad.ServicioOtpIdentidad>(http =>
        {
            if (Uri.TryCreate(configuracion["IDENTIDAD_URL"], UriKind.Absolute, out var url)
                && url.Scheme is "http" or "https" && url.UserInfo.Length == 0)
                http.BaseAddress = url;
            http.Timeout = TimeSpan.FromSeconds(5);
        })
            .AddHttpMessageHandler(sp => new Seguridad.ManejadorDeTokenDeServicio(
                sp.GetRequiredService<IHttpClientFactory>(),
                sp.GetRequiredService<IConfiguration>()))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddHttpClient(Seguridad.ManejadorDeTokenDeServicio.NombreClienteToken,
                http => http.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<IBecaRepository, BecaRepository>();
        services.AddScoped<Application.Seguimiento.IAlertasDeReporte, AlertasDeReporte>();
        services.AddScoped<Application.Seguimiento.INotificador, NotificadorDeAlertasDeReporte>();
        services.AddScoped<Seguimiento.ProcesoDeAlertasDeReporte>();
        services.AddScoped<Application.Seguimiento.AlertarReportesNoEntregados>();
        services.TryAddScoped<Application.Seguimiento.IIntervaloAcademico, Seguimiento.IntervaloAcademicoHttp>();
        int Positivo(string clave, int defecto) =>
            int.TryParse(configuracion["GESTION_BECAS_ALERTAS_REPORTE:" + clave], out var valor) && valor > 0 ? valor : defecto;
        services.AddSingleton(new Application.Seguimiento.OpcionesDeAlertas(
            Positivo("INTERVALO_DIAS", 7), Positivo("TAMANO_LOTE", 100),
            configuracion["GESTION_BECAS_ALERTAS_REPORTE:URL_BASE_BECAS"]));
        services.AddScoped<IBecasQueries, BecasQueries>();
        services.AddScoped<Application.LineaDeTiempo.IFuenteDeLineaDeTiempo, FuenteLocalDeLineaDeTiempo>();
        services.AddHttpClient<Application.LineaDeTiempo.IContextoDePersonal, Mensajeria.ContextoDePersonalHttp>(http => http.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler(sp => new Seguridad.ManejadorDeTokenDeServicio(
                sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<IConfiguration>()));
        services.AddHttpClient<Application.LineaDeTiempo.IReporteriaDeBecas, Mensajeria.ReporteriaDeBecasHttp>(http => http.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<Application.Pausas.IPausasDelTitular, PausasDelTitular>();
        services.AddSingleton(new Application.Pausas.PoliticaDeUrgenciaDePausa(
            configuracion.GetValue("Pausas:DiasDeAntelacionUrgente", 3)));
        services.AddScoped<Application.Conclusion.IFinDePeriodo, ConsultaDePeriodosHttp>();
        services.AddHttpClient<Application.Conclusion.IConsultaDeDesembolsosPendientes, Mensajeria.ConsultaDeDesembolsosPendientesHttp>(http =>
            http.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<Application.Conclusion.IAvanceDeConclusion, AvanceDeConclusionRepository>();
        services.AddScoped<Application.Conclusion.ProcesarConclusion>();
        services.AddScoped<Mensajeria.ProcesoDeConclusion>();
        services.AddSingleton(new Application.Conclusion.PoliticaDeGracia(
            configuracion.GetValue("ConclusionDeBecas:DiasDeGracia", 5)));
        services.AddScoped<IBitacoraDeAuditoria, BitacoraDeAuditoria>();
        services.AddScoped<IRegistroDeEventosProcesados, RegistroDeEventosProcesados>();
        services.AddScoped<Application.Seguimiento.ISeguimientos, Seguimientos>();
        services.AddScoped<Application.Seguimiento.IAlmacenDeArchivos, AlmacenDeArchivos>();
        services.AddHttpClient<Application.Seguimiento.IConfiguracionDelPrograma, ConfiguracionAcademicaHttp>(c => c.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<UnidadDeTrabajo>();
        services.AddScoped<IUnidadDeTrabajo>(sp => sp.GetRequiredService<UnidadDeTrabajo>());

        services.AddSingleton<TraductorDeEventosDeOutbox>();
        services.AddScoped<DespachadorDeOutbox>();
        services.AddHttpClient(DespachadorDeOutbox.NombreHttpClient, http => http.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler(sp => new Seguridad.ManejadorDeTokenDeServicio(
                sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<IConfiguration>(), "GESTION_BECAS_EVENTOS"));
        services.AddHttpClient(DespachadorDeOutbox.NombreHttpClientProgramas, http => http.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

        services.AddScoped<IConsultaDePeriodos, ConsultaDePeriodosHttp>();
        services.AddHttpClient(ConsultaDePeriodosHttp.NombreHttpClient, http => http.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<EmisionDeEnsayo>();
        services.AddScoped<Application.Seguimiento.IIdentificacionAcademica>(sp => sp.GetRequiredService<EmisionDeEnsayo>());
        services.AddScoped<ConsultasDeOtorgamiento>();
        services.AddScoped<GestionarReservaDeRenovacion>();
        services.AddScoped<IReservaDeRenovacion, Programas.ReservaDeRenovacionHttp>();
        services.AddScoped<Renovaciones.IntentosDeReserva>();
        services.AddScoped<IIntentosDeReserva>(sp => sp.GetRequiredService<Renovaciones.IntentosDeReserva>());
        services.AddScoped<Renovaciones.RecuperarReservasDeRenovacion>();
        services.AddScoped<ContextosDeRenovacion>();
        services.AddScoped<IVentanasDeRenovacion, VentanasDeRenovacionRepository>();
        services.AddScoped<IConflictoDeInteresPort, AutorizacionParaReactivar>();
        services.AddScoped<IPeriodoDeReactivacion, ConsultaDePeriodosHttp>();
        services.AddScoped<IConstanciasDeMatricula, ReportesAcademicosCertificados>();
        services.AddScoped<ReportesAcademicosCertificados>();
        services.AddScoped<EvaluacionesDePermanencia>();
        services.AddScoped<CertificacionAcademica>();
        services.AddScoped<Universidades.ProcesoDeConsultasAcademicas>();
        services.AddScoped<Application.Seguimiento.ConsultarReportesDeUniversidades>();
        int EnteroPositivo(string clave, int valor) =>
            int.TryParse(configuracion["GESTION_BECAS_CONSULTAS:" + clave], out var n) && n > 0 ? n : valor;
        services.AddSingleton(new Application.Seguimiento.PoliticaDeConsulta(
            EnteroPositivo("INTENTOS", 3),
            EnteroPositivo("INTERVALO_MINUTOS", 5)));
        services.AddHttpClient("Academico", c =>
        {
            c.Timeout = TimeSpan.FromSeconds(EnteroPositivo("TIMEOUT", 10));
            c.MaxResponseContentBufferSize = 65536;
        }).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<Domain.Seguimiento.IFabricaDeProveedores, Universidades.FabricaDeProveedoresAcademicos>();
        services.AddScoped<IContextosDeRenovacion>(sp => sp.GetRequiredService<ContextosDeRenovacion>());
        services.AddHttpClient(EmisionDeEnsayo.ClienteHttp, http => http.Timeout = TimeSpan.FromSeconds(8))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

        if (bool.TryParse(configuracion["Hangfire:Habilitado"], out var hangfireHabilitado) && hangfireHabilitado)
        {
            var cadenaDeConexion = CadenaDeConexion.Resolver(configuracion);
            services.AddHangfire(cfg => cfg
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UsePostgreSqlStorage(
                    c => c.UseNpgsqlConnection(cadenaDeConexion),
                    new PostgreSqlStorageOptions { SchemaName = EsquemaHangfire }));

            services.AddHangfireServer(opts => opts.SchedulePollingInterval = TimeSpan.FromSeconds(5));
            services.AddHostedService<ProgramadorDeOutboxHostedService>();
        }

        return services;
    }
}
