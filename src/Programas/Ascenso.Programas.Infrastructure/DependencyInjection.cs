using Ascenso.Programas.Application.Historial;
using Ascenso.Programas.Application.Compromisos;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Programas.Presupuesto;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Aperturas;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Donantes;
using Ascenso.Programas.Application.Periodos;
using Ascenso.Programas.Application.Programas.Aportes;
using Ascenso.Programas.Application.Programas.Configurar;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Domain.Ofertas.Events;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Infrastructure.Adapters;
using Ascenso.Programas.Infrastructure.Mensajeria;
using Hangfire;
using Hangfire.PostgreSql;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using Ascenso.Programas.Infrastructure.Auditing;
using Ascenso.Programas.Infrastructure.Notifications;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Conversiones;
using Ascenso.Programas.Infrastructure.Persistence.Repositories;
using Ascenso.Programas.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Programas.Infrastructure;

public static class DependencyInjection
{
    public static bool EscrituraDeOtorgamientoPausada(IConfiguration configuracion)
        => bool.TryParse(configuracion["Otorgamiento:EscrituraPausada"], out var pausada) && pausada;
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // PostgreSQL de la base común (ascenso_programas); sin valores por defecto con credenciales (design decisión 2).
        var cadena = CadenaDeConexion.Desde(configuration);

        services.AddDbContext<BecasDbContext>(options => BecasDbContext.Opciones(options, cadena));

        services.AddScoped<IProgramaRepository, ProgramaRepository>();
        services.AddScoped<IProgramaDeBecaRepository, ProgramaDeBecaRepository>();
        services.AddHttpClient(PostulacionesParaOtorgamientoHttp.NombreCliente);
        services.AddScoped<IPostulacionesParaOtorgamiento, PostulacionesParaOtorgamientoHttp>();
        services.AddHttpClient(ConsultaDeSeleccionHttp.NombreCliente, cliente => cliente.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<ConsultaDeSeleccionHttp>();
        services.AddHttpClient<PeriodosParaDesembolsosHttp>(cliente => cliente.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IBitacora, BitacoraWriter>();
        services.AddSingleton<INotificador, NotificadorAdapter>();
        services.AddSingleton<IReloj, SystemReloj>();
        services.AddScoped<IUsuarioActual, UsuarioActualContext>();

        AgregarAutorizacion(services, configuration);
        AgregarIntegracionesAreas67(services, configuration);

        services.AddSingleton<IPeriodoAcademicoReader, PeriodoAcademicoReader>();
        services.AddSingleton<IUsuarioReader, UsuarioReader>();

        // HU-29: el agregado Donante real reemplaza al lector simulado de la HU-26.
        services.AddScoped<DonanteRepository>();
        services.AddScoped<IDonanteRepository>(sp => sp.GetRequiredService<DonanteRepository>());
        services.AddScoped<IDonanteReader>(sp => sp.GetRequiredService<DonanteRepository>());
        services.AddScoped<IAportesReader, AportesReader>();

        // HU-30: universidades aliadas. Los datos bancarios se cifran con PROGRAMAS_CLAVE_CIFRADO (sin valor por defecto).
        CifradoDeDatosSensibles.ConfigurarDesde(configuration[CifradoDeDatosSensibles.ClaveDeConfiguracion]);
        services.AddScoped<ICompensaciones, Compensaciones>();
        services.AddScoped<IUniversidadAliadaRepository, UniversidadAliadaRepository>();
        services.AddScoped<IUniversidadesElegiblesReader, UniversidadesAliadasReader>();
        services.AddScoped<IProgramasQueUsanUniversidad, ProgramasQueUsanUniversidadReader>();
        services.AddScoped<IUsoDeCostosDeMatricula, UsoDeCostosDeMatriculaReader>();
        services.AddScoped<IVistaDePresupuesto, VistaDePresupuesto>();
        services.AddScoped<IOfertaRepository, OfertaRepository>();
        services.AddScoped<IBecarioRepository, BecarioRepository>();
        services.AddScoped<ICompromisoRepository, CompromisoRepository>();
        services.AddScoped<IConsultaEstadoBeca, ConsultaEstadoBeca>();
        services.AddScoped<IConflictosDeInteres, ConflictosDeInteresReader>();
        services.AddScoped<IHistorialDeBecas, HistorialDeBecasRepository>();
        services.AddScoped<IBeneficiosParaPostular, BeneficiosParaPostularReader>();
        foreach (var tipo in LiberacionDeReservaPorBecaFinalizada.Tipos)
            services.AddScoped<IManejadorDeEventoDeIntegracion>(sp =>
                new LiberacionDeReservaPorBecaFinalizada(tipo, sp.GetRequiredService<BecasDbContext>(),
                    sp.GetRequiredService<IProgramaRepository>(), sp.GetRequiredService<IPublisher>()));
        foreach (var tipo in ContabilidadDeDesembolsos.Tipos)
            services.AddScoped<IManejadorDeEventoDeIntegracion>(sp =>
                new ContabilidadDeDesembolsos(tipo, sp.GetRequiredService<BecasDbContext>(),
                    sp.GetRequiredService<IProgramaRepository>(), sp.GetRequiredService<IPublisher>(),
                    sp.GetRequiredService<PeriodosParaDesembolsosHttp>(), sp.GetRequiredService<IBitacora>(),
                    sp.GetRequiredService<IReloj>(), sp.GetRequiredService<ILogger<ContabilidadDeDesembolsos>>()));
        foreach (var tipo in ManejadorDelHistorial.Tipos)
            services.AddScoped<IManejadorDeEventoDeIntegracion>(sp =>
                ManejadorDelHistorial.Crear(tipo, sp.GetRequiredService<BecasDbContext>(), sp.GetRequiredService<IReloj>()));
        services.AddScoped<IManejadorDeEventoDeIntegracion, ManejadorDeConflictoDeInteresDeclarado>();
        services.AddScoped<IManejadorDeEventoDeIntegracion, ManejadorDeOfertaDeGestion>();
        services.AddSingleton<IGeneradorDeDocumentoDelCompromiso, GeneradorDeDocumentoDelCompromisoPdf>();
        foreach (var tipo in ManejadorDeEstadoDeBeca.Estados.Keys)
            services.AddScoped<IManejadorDeEventoDeIntegracion>(sp =>
                ManejadorDeEstadoDeBeca.Todos(sp.GetRequiredService<BecasDbContext>(), sp.GetRequiredService<IReloj>()).Single(m => m.Tipo == tipo));
        services.AddScoped<AlertaDeCompromisosVencidos>();
        services.AddTransient<TrabajoAlertarCompromisosVencidos>();
        services.AddScoped<IBecasVigentesReader, BecasVigentesReader>();
        services.AddScoped<IPostulacionesSeleccionadasReader, PostulacionesSeleccionadasReader>();
        services.AddSingleton<IGeneradorDeCartaDeOtorgamiento, GeneradorDeCartaPdf>();
        services.AddScoped<IManejadorDeEventoDeIntegracion, ManejadorDeRankingEmitido>();
        services.AddScoped<IManejadorDeEventoDeIntegracion, ManejadorDePostulanteDeListaDeEsperaPropuesto>();
        services.AddScoped<VencimientoDeConvenios>();
        services.AddTransient<TrabajoVencerConvenios>();
        services.AddScoped<ExpiracionDeOfertas>();
        services.AddTransient<TrabajoExpirarOfertas>();
        services.AddScoped<IRepositorioDeAperturasAcademicas, RepositorioDeAperturasAcademicas>();
        services.AddScoped<EmisionDeAperturasAcademicas>(sp => new EmisionDeAperturasAcademicas(
            sp.GetRequiredService<ICalendarioParaAperturas>(),
            sp.GetRequiredService<IRepositorioDeAperturasAcademicas>(),
            sp.GetRequiredService<IReloj>(),
            mensaje => sp.GetRequiredService<ILogger<EmisionDeAperturasAcademicas>>().LogWarning("{Mensaje}", mensaje)));
        services.AddTransient<TrabajoEmitirAperturasAcademicas>();

        // Documentos del convenio en Firebase (CA-30.5) si está configurado; en desarrollo, el almacén local
        // (AgregarAdaptadoresSimuladosDeDesarrollo). Fuera de desarrollo, sin Firebase el servicio no arranca.
        var bucket = configuration[AlmacenFirebase.ClaveBucket];
        if (!string.IsNullOrWhiteSpace(bucket))
        {
            var credenciales = configuration[AlmacenFirebase.ClaveCredenciales]
                ?? throw new InvalidOperationException($"Falta {AlmacenFirebase.ClaveCredenciales} para usar Firebase Storage. Ver .env.example.");
            services.AddSingleton<IAlmacenDeDocumentos>(_ => new AlmacenFirebase(bucket, credenciales));
        }

        var identidad = configuration["AREA7_ADMINISTRACION_URL"];
        if (!string.IsNullOrWhiteSpace(identidad))
        {
            if (!Uri.TryCreate(identidad.Trim().TrimEnd('/') + "/", UriKind.Absolute, out var url)
                || url.Scheme is not ("http" or "https") || url.UserInfo.Length != 0
                || url.Query.Length != 0 || url.Fragment.Length != 0)
                throw new InvalidOperationException("AREA7_ADMINISTRACION_URL no es una URL válida de Identidad.");
            services.AddHttpClient<IServicioOtp, ServicioOtpIdentidad>(http =>
            {
                http.BaseAddress = url;
                http.Timeout = TimeSpan.FromSeconds(10);
            }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        }

        AgregarOutbox(services);
        AgregarDespachoDeEventos(services, configuration, cadena);

        return services;
    }

    /// <summary>
    /// Autorización dinámica D-A7-08 (HU-76/HU-77): HTTP si existe AREA7_AUTORIZACION_URL y, si no está
    /// configurada, fail-closed 503 en tiempo de solicitud sin lanzar al construir DI. En Development/Testing,
    /// AgregarAdaptadoresSimuladosDeDesarrollo sustituye por AutorizacionSimulada cuando corresponde.
    /// </summary>
    private static void AgregarAutorizacion(IServiceCollection services, IConfiguration configuracion)
    {
        var url = configuracion[AutorizacionHttp.ClaveUrl]?.Trim();
        if (Uri.TryCreate(url, UriKind.Absolute, out var baseUri)
            && baseUri.Scheme is "http" or "https" && baseUri.UserInfo.Length == 0)
        {
            services.AddHttpClient(AutorizacionHttp.NombreCliente, http =>
                {
                    http.BaseAddress = new Uri(baseUri.AbsoluteUri.TrimEnd('/') + "/");
                    http.Timeout = TimeSpan.FromSeconds(5);
                })
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
            services.AddScoped<IAutorizacion>(sp => new AutorizacionHttp(
                sp.GetRequiredService<IHttpClientFactory>().CreateClient(AutorizacionHttp.NombreCliente),
                configuracion,
                sp.GetService<ILogger<AutorizacionHttp>>()));
            return;
        }

        services.AddSingleton<IAutorizacion, AutorizacionNoDisponible>();
    }

    private static void AgregarIntegracionesAreas67(IServiceCollection services, IConfiguration configuracion)
    {
        services.AddHttpClient(ConsultaContactoUsuarioHttp.NombreCliente, http => http.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<IConsultaContactoUsuario>(sp => new ConsultaContactoUsuarioHttp(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(ConsultaContactoUsuarioHttp.NombreCliente),
            configuracion,
            sp.GetService<ILogger<ConsultaContactoUsuarioHttp>>()));

        services.AddScoped<IResolutorDePeriodoPorCodigo, ResolutorDePeriodoPorCodigoHttp>();
        services.AddScoped<IConsultaUsoDePeriodoProgramas, ConsultaUsoDePeriodoProgramas>();

        services.AddHttpClient(CalendarioParaAperturasHttp.NombreCliente, http => http.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<ICalendarioParaAperturas>(sp => new CalendarioParaAperturasHttp(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(CalendarioParaAperturasHttp.NombreCliente),
            configuracion,
            sp.GetService<ILogger<CalendarioParaAperturasHttp>>()));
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

        const string prefijoBecas = "PROGRAMAS_GESTION_BECAS";
        const string prefijoEvaluacion = "PROGRAMAS_EVALUACION";
        const string prefijoAdministracion = "PROGRAMAS_ADMINISTRACION";
        const string prefijoComunicaciones = "PROGRAMAS_COMUNICACIONES";
        var destinoAdministracion = PublicadorDeEventosAutenticados.DestinoDesde(configuracion, prefijoAdministracion);
        var destinoComunicaciones = PublicadorDeEventosAutenticados.DestinoDesde(configuracion, prefijoComunicaciones);
        var destinoBecas = PublicadorDeEventosAutenticados.DestinoDesde(configuracion, prefijoBecas);
        var destinoEvaluacion = PublicadorDeEventosAutenticados.DestinoDesde(configuracion, prefijoEvaluacion);

        var destinos = PublicadorDeIntegracionHttp.DestinosDesde(configuracion[PublicadorDeIntegracionHttp.ClaveDestinos])
            .Where(d => d != destinoBecas && d != destinoEvaluacion && d != destinoAdministracion && d != destinoComunicaciones).ToArray();
        var destinoBitacora = PublicadorDeIntegracionHttp.DestinoBitacoraDesde(configuracion);
        services.AddHttpClient(ManejadorTokenDeEventos.NombreClienteToken, http => http.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddHttpClient(nameof(PublicadorDeIntegracionHttp), http => http.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler(sp => new ManejadorTokenDeEventos(
                sp.GetRequiredService<IHttpClientFactory>(), configuracion));
        services.AddHttpClient(PublicadorDeEventosAutenticados.Cliente, http => http.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddHttpClient(PublicadorDeResultadosDePostulacion.Cliente, http => http.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        var basePostulaciones = configuracion["AREA1_CICLOS_URL"];
        services.AddScoped<IPublicadorDeIntegracion>(sp =>
        {
            var clientes = sp.GetRequiredService<IHttpClientFactory>();
            IPublicadorDeIntegracion publicador = new PublicadorDeIntegracionHttp(
                clientes.CreateClient(nameof(PublicadorDeIntegracionHttp)), destinos,
                sp.GetRequiredService<IServiceScopeFactory>(), destinoBitacora);
            if (destinoBecas is not null)
                publicador = new PublicadorDeEventosAutenticados(publicador, clientes, configuracion,
                    destinoBecas, prefijoBecas,
                    [nameof(OfertaAceptada), nameof(CompromisoAprobado),
                     EmisionDeAperturasAcademicas.TipoPeriodoDeReporteAbierto,
                     EmisionDeAperturasAcademicas.TipoVentanaDeRenovacionAbierta]);
            if (destinoEvaluacion is not null)
                publicador = new PublicadorDeEventosAutenticados(publicador, clientes, configuracion,
                    destinoEvaluacion, prefijoEvaluacion,
                    [nameof(OfertaEmitida), nameof(OfertaRechazada), nameof(OfertaExpirada)]);
            if (destinoAdministracion is not null)
                publicador = new PublicadorDeEventosAutenticados(publicador, clientes, configuracion,
                    destinoAdministracion, prefijoAdministracion, ["BecarioHabilitado"]);
            if (destinoComunicaciones is not null)
                publicador = new PublicadorDeEventosAutenticados(publicador, clientes, configuracion,
                    destinoComunicaciones, prefijoComunicaciones,
                    ["BecarioHabilitado", "OfertaAceptada", "CompromisoRequerido", "CompromisoCargado", "CompromisoRechazado", "CompromisoNoEntregadoATiempo"]);
            if (string.IsNullOrWhiteSpace(basePostulaciones)) return publicador;
            var destino = new Uri(basePostulaciones.TrimEnd('/') + "/integracion/eventos/resultados-postulacion", UriKind.Absolute);
            return new PublicadorDeResultadosDePostulacion(publicador, clientes, configuracion, destino);
        });

        if (!string.IsNullOrWhiteSpace(configuracion[ClaveHangfireHabilitado])
            && !configuracion.GetValue<bool>(ClaveHangfireHabilitado))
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

    public const string ClaveCarpetaDelAlmacenLocal = "Almacen:CarpetaLocal";

    /// <summary>
    /// HU-30 (D-A2-08): adaptadores simulados solo para Development y pruebas. Almacén de documentos en una carpeta
    /// local si falta Firebase y OTP simulado solo si no se configuró Administración.
    /// </summary>
    public static IServiceCollection AgregarAdaptadoresSimuladosDeDesarrollo(this IServiceCollection services, IConfiguration configuration)
    {
        if (services.All(d => d.ServiceType != typeof(IAlmacenDeDocumentos)))
        {
            var carpeta = configuration[ClaveCarpetaDelAlmacenLocal]
                          ?? Path.Combine(Path.GetTempPath(), "ascenso-programas-documentos");
            services.AddSingleton<IAlmacenDeDocumentos>(_ => new AlmacenLocalSimulado(carpeta));
        }

        if (services.All(d => d.ServiceType != typeof(IServicioOtp)))
        {
            services.AddSingleton<ServicioOtpSimulado>();
            services.AddSingleton<IServicioOtp>(sp => sp.GetRequiredService<ServicioOtpSimulado>());
        }

        services.AddHttpContextAccessor();
        var banderaAutorizacion = configuration[AutorizacionSimulada.ClaveUsar];
        var usarAutorizacionSimulada = bool.TryParse(banderaAutorizacion, out var explicita)
            ? explicita
            : string.IsNullOrWhiteSpace(configuration[AutorizacionHttp.ClaveUrl]);
        if (usarAutorizacionSimulada)
        {
            services.RemoveAll<IAutorizacion>();
            services.AddSingleton<AutorizacionSimulada>();
            services.AddSingleton<IAutorizacion>(sp => sp.GetRequiredService<AutorizacionSimulada>());
        }

        var urlAdministracion = !string.IsNullOrWhiteSpace(configuration["AREA7_ADMINISTRACION_URL"])
            ? configuration["AREA7_ADMINISTRACION_URL"]
            : configuration[AutorizacionHttp.ClaveUrl];
        if (string.IsNullOrWhiteSpace(urlAdministracion))
        {
            services.RemoveAll<IConsultaContactoUsuario>();
            services.AddSingleton<IConsultaContactoUsuario, ConsultaContactoUsuarioSimulada>();
        }

        if (string.IsNullOrWhiteSpace(configuration["AREA7_CALENDARIO_URL"]))
        {
            services.RemoveAll<IResolutorDePeriodoPorCodigo>();
            services.AddSingleton<IResolutorDePeriodoPorCodigo, ResolutorDePeriodoPorCodigoSimulado>();
        }

        return services;
    }

    /// <summary>Fuera de desarrollo, el servicio no arranca sin los adaptadores reales (D-A2-08).</summary>
    public static void VerificarAdaptadoresRequeridos(IServiceCollection services)
    {
        if (services.All(d => d.ServiceType != typeof(IAlmacenDeDocumentos)))
            throw new InvalidOperationException(
                $"Falta el almacén de documentos: configure {AlmacenFirebase.ClaveBucket} y {AlmacenFirebase.ClaveCredenciales} (ver .env.example).");
        if (services.All(d => d.ServiceType != typeof(IServicioOtp)))
            throw new InvalidOperationException(
                "Falta el servicio de códigos de un solo uso del Área 7 (Identidad). El OTP simulado solo existe en desarrollo.");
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
        // HU-30 (paso 8): vencimiento diario de convenios a las 00:05 hora de Caracas.
        _trabajos.AddOrUpdate<TrabajoVencerConvenios>(TrabajoVencerConvenios.Id, t => t.Ejecutar(), Cron.Daily(0, 5),
            new RecurringJobOptions { TimeZone = ZonaHorariaDeCaracas() });
        // HU-37 (FA-3): alerta diaria de compromisos no entregados a las 00:10 hora de Caracas.
        _trabajos.AddOrUpdate<TrabajoAlertarCompromisosVencidos>(TrabajoAlertarCompromisosVencidos.Id, t => t.Ejecutar(), Cron.Daily(0, 10),
            new RecurringJobOptions { TimeZone = ZonaHorariaDeCaracas() });
        // HU-36: expiración de ofertas no respondidas cada 5 minutos (doc 15).
        _trabajos.AddOrUpdate<TrabajoExpirarOfertas>(TrabajoExpirarOfertas.Id, t => t.Ejecutar(), "*/5 * * * *");
        // §2.2: emisión idempotente de aperturas académicas para programas Vigentes.
        _trabajos.AddOrUpdate<TrabajoEmitirAperturasAcademicas>(TrabajoEmitirAperturasAcademicas.Id,
            t => t.Ejecutar(), Cron.Daily(0, 15), new RecurringJobOptions { TimeZone = ZonaHorariaDeCaracas() });
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;

    private static TimeZoneInfo ZonaHorariaDeCaracas()
    {
        foreach (var id in new[] { "America/Caracas", "Venezuela Standard Time" })
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zona)) return zona;
        return TimeZoneInfo.CreateCustomTimeZone("Caracas", TimeSpan.FromHours(-4), "Caracas", "Caracas");
    }
}

/// <summary>HU-30 (paso 8, CA-30.4): trabajo diario de Hangfire que vence los convenios cuya fecha de fin pasó.</summary>
/// <summary>HU-37: trabajo de Hangfire que alerta los compromisos vencidos sin entregar.</summary>
public sealed class TrabajoAlertarCompromisosVencidos
{
    public const string Id = "programas-alertar-compromisos-vencidos";
    private readonly AlertaDeCompromisosVencidos _alerta;
    private readonly IConfiguration _configuracion;

    public TrabajoAlertarCompromisosVencidos(AlertaDeCompromisosVencidos alerta, IConfiguration configuracion)
        => (_alerta, _configuracion) = (alerta, configuracion);

    public Task Ejecutar() => DependencyInjection.EscrituraDeOtorgamientoPausada(_configuracion)
        ? Task.CompletedTask : _alerta.AlertarAsync(CancellationToken.None);
}

/// <summary>HU-36: trabajo de Hangfire que expira las ofertas Emitidas con la fecha límite vencida.</summary>
public sealed class TrabajoExpirarOfertas
{
    public const string Id = "programas-expirar-ofertas";
    private readonly ExpiracionDeOfertas _expiracion;
    private readonly IConfiguration _configuracion;

    public TrabajoExpirarOfertas(ExpiracionDeOfertas expiracion, IConfiguration configuracion)
        => (_expiracion, _configuracion) = (expiracion, configuracion);

    public Task Ejecutar() => DependencyInjection.EscrituraDeOtorgamientoPausada(_configuracion)
        ? Task.CompletedTask : _expiracion.ExpirarVencidasAsync(CancellationToken.None);
}

public sealed class TrabajoVencerConvenios
{
    public const string Id = "programas-vencer-convenios";
    private readonly VencimientoDeConvenios _vencimiento;

    public TrabajoVencerConvenios(VencimientoDeConvenios vencimiento) => _vencimiento = vencimiento;

    public Task Ejecutar() => _vencimiento.VencerCumplidosAsync(CancellationToken.None);
}
