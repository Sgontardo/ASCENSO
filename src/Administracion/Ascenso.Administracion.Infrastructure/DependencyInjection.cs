using Ascenso.Administracion.Application.Autorizacion;
using Ascenso.Administracion.Infrastructure.Autorizacion;
using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Calendario;
using Ascenso.Administracion.Application.Conflictos;
using Ascenso.Administracion.Application.Cuentas;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Application.Verificacion;
using Ascenso.Administracion.Infrastructure.Calendario;
using Ascenso.Administracion.Infrastructure.Conflictos;
using Ascenso.Administracion.Infrastructure.Cuentas;
using Ascenso.Administracion.Infrastructure.Contexto;
using Ascenso.Administracion.Infrastructure.Mensajeria;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Ascenso.Administracion.Infrastructure.Seguridad;
using Ascenso.Administracion.Infrastructure.Usuarios;
using Ascenso.Administracion.Infrastructure.Verificacion;
using Hangfire.PostgreSql;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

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

        services.AgregarProveedorDeTokenDeServicio(configuracion);
        AgregarCalendario(services, configuracion);
        AgregarConflictos(services, configuracion);
        AgregarVerificacion(services, configuracion);
        AgregarUsuarios(services, configuracion);
        AgregarCuentas(services, configuracion);
        AgregarMensajeria(services, configuracion, cadena);

        return services;
    }

    /// <summary>Calendario académico (HU-78): repositorio, lectura, fecha de la Fundación y consulta de uso.</summary>
    private static void AgregarCalendario(IServiceCollection services, IConfiguration configuracion)
    {
        services.AddScoped<ICalendarioAcademicoRepository, CalendarioAcademicoRepository>();
        services.AddScoped<ILecturaDelCalendario, LecturaDelCalendario>();
        services.AddSingleton<IFechaDeLaFundacion, FechaDeLaFundacion>();
        services.AddTransient<TrabajoCambiarPeriodoSegunFecha>();
        services.AddTransient<TrabajoVerificarPeriodoSiguiente>();

        if (configuracion.GetValue<bool>(ConsultaDeUsoDePeriodoSimulada.ClaveUsar))
            services.AddSingleton<IConsultaDeUsoDePeriodo, ConsultaDeUsoDePeriodoSimulada>();
        else if (ConsultaDeUsoDePeriodoHttp.TieneUrlsValidas(configuracion))
        {
            services.AddHttpClient(ConsultaDeUsoDePeriodoHttp.NombreCliente, http =>
                {
                    http.Timeout = TimeSpan.FromSeconds(5);
                })
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
                .AddHttpMessageHandler(sp => new ManejadorTokenDeServicio(
                    sp.GetRequiredService<ProveedorDeTokenDeServicio>(), configuracion,
                    ConsultaDeUsoDePeriodoHttp.ClaveClienteId, ConsultaDeUsoDePeriodoHttp.ClaveClienteSecreto,
                    sp.GetRequiredService<IHostEnvironment>()));
            services.AddSingleton<IConsultaDeUsoDePeriodo>(sp => new ConsultaDeUsoDePeriodoHttp(
                sp.GetRequiredService<IHttpClientFactory>().CreateClient(ConsultaDeUsoDePeriodoHttp.NombreCliente),
                configuracion, sp.GetRequiredService<ILogger<ConsultaDeUsoDePeriodoHttp>>()));
        }
        else
            services.AddSingleton<IConsultaDeUsoDePeriodo, ConsultaDeUsoDePeriodoNoDisponible>();
    }

    /// <summary>Conflictos de interés (HU-79): registro único, reasignaciones y directorio del personal.</summary>
    private static void AgregarConflictos(IServiceCollection services, IConfiguration configuracion)
    {
        services.AddScoped<IConflictosDeInteresRepository, ConflictosDeInteresRepository>();
        services.AddScoped<IResponsablesAlternosRepository, ResponsablesAlternosRepository>();
        services.AddScoped<ILecturaDeConflictos, LecturaDeConflictos>();
        services.AddScoped<IManejadorDeEventoRecibido, ManejadorDeConflictoDelComite>();

        if (configuracion.GetValue<bool>(DirectorioDePersonalSimulado.ClaveUsar))
            services.AddSingleton<IDirectorioDePersonal, DirectorioDePersonalSimulado>();
        else
            services.AddScoped<IDirectorioDePersonal, DirectorioDePersonalDesdeUsuarios>(); // HU-75
    }

    /// <summary>
    /// Código de verificación de operaciones sensibles (Desembolsos, HU-41 y HU-43). El correo de la cuenta sale de
    /// Keycloak; sin SMTP el envío no está disponible (la API usa el log solo en Development).
    /// </summary>
    /// <summary>Usuarios internos (HU-75), tipos de usuario (HU-76) y proveedor de identidad.</summary>
    private static void AgregarUsuarios(IServiceCollection services, IConfiguration configuracion)
    {
        services.AddScoped<IUsuariosRepository, UsuariosRepository>();
        services.AddScoped<ILecturaDeUsuarios, LecturaDeUsuarios>();
        services.AddScoped<ICatalogoDeTipos, CatalogoDeTiposEnBase>();
        services.AddScoped<ITiposDeUsuarioRepository, TiposDeUsuarioRepository>();
        services.AddScoped<ILecturaDeTipos, LecturaDeTipos>();

        // HU-77: servicio de autorización.
        services.AddScoped<IFuenteDeContextoDeAutorizacion, FuenteDeContextoDeAutorizacion>();
        services.AddScoped<IAccesosDenegadosRepository, AccesosDenegadosRepository>();

        if (configuracion.GetValue<bool>(ProveedorDeIdentidadSimulado.ClaveUsar))
            services.AddSingleton<ProveedorDeIdentidadSimulado>()
                .AddSingleton<IProveedorDeIdentidad>(sp => sp.GetRequiredService<ProveedorDeIdentidadSimulado>());
        else if (!string.IsNullOrWhiteSpace(configuracion[DirectorioDeCuentasKeycloak.ClaveClienteId]))
        {
            services.AddHttpClient<ProveedorDeIdentidadKeycloak>(http => http.Timeout = TimeSpan.FromSeconds(10));
            services.AddSingleton<IProveedorDeIdentidad>(sp => sp.GetRequiredService<ProveedorDeIdentidadKeycloak>());
        }
        else
            services.AddSingleton<IProveedorDeIdentidad, ProveedorDeIdentidadNoDisponible>();
    }

    /// <summary>
    /// Cuentas de postulantes y becarios (HU-73): repositorio, rol Becario por eventos de Programas y traducción de los
    /// eventos de Keycloak a la bitácora.
    /// </summary>
    private static void AgregarCuentas(IServiceCollection services, IConfiguration configuracion)
    {
        services.AddScoped<ICuentasRepository, CuentasRepository>();
        services.AddScoped<IRegistroDeEventosDeIdentidad, RegistroDeEventosDeIdentidad>();
        services.AddSingleton(new PoliticaDeBloqueo(configuracion.GetValue<int?>(PoliticaDeBloqueo.Clave) ?? 5));
        services.AddTransient<TrabajoTraducirEventosDeIdentidad>();
        foreach (var tipo in new[] { "BecarioHabilitado", "OfertaAceptada", "OfertaDeBecaAceptada" })
            services.AddScoped<IManejadorDeEventoRecibido>(sp => new ManejadorDeRolDeBecario(sp.GetRequiredService<MediatR.ISender>(), tipo));
        foreach (var tipo in new[] { "PerfilDePostulanteActualizado", "PerfilDePostulanteRegistrado" })
            services.AddScoped<IManejadorDeEventoRecibido>(sp => new ManejadorDeIdentificacionDeCuenta(sp.GetRequiredService<MediatR.ISender>(), tipo));

        if (configuracion.GetValue<bool>(ProveedorDeIdentidadSimulado.ClaveUsar))
            services.AddSingleton<FuenteDeEventosSimulada>()
                .AddSingleton<IFuenteDeEventosDeIdentidad>(sp => sp.GetRequiredService<FuenteDeEventosSimulada>());
        else if (!string.IsNullOrWhiteSpace(configuracion[DirectorioDeCuentasKeycloak.ClaveClienteId]))
        {
            services.AddHttpClient<ClienteDeAdministracionKeycloak>(http => http.Timeout = TimeSpan.FromSeconds(10));
            services.AddScoped<IFuenteDeEventosDeIdentidad, FuenteDeEventosDeKeycloak>();
        }
        else
            services.AddSingleton<IFuenteDeEventosDeIdentidad, FuenteDeEventosNoDisponible>();
    }

    private static void AgregarVerificacion(IServiceCollection services, IConfiguration configuracion)
    {
        services.AddScoped<ICodigosDeVerificacionRepository, CodigosDeVerificacionRepository>();

        if (configuracion.GetValue<bool>(DirectorioDeCuentasSimulado.ClaveUsar))
            services.AddSingleton<IDirectorioDeCuentas, DirectorioDeCuentasSimulado>();
        else if (!string.IsNullOrWhiteSpace(configuracion[DirectorioDeCuentasKeycloak.ClaveClienteId]))
        {
            services.AddHttpClient<DirectorioDeCuentasKeycloak>(http => http.Timeout = TimeSpan.FromSeconds(5));
            services.AddSingleton<IDirectorioDeCuentas>(sp => sp.GetRequiredService<DirectorioDeCuentasKeycloak>());
        }
        else
            services.AddSingleton<IDirectorioDeCuentas, DirectorioDeCuentasNoDisponible>();

        if (string.IsNullOrWhiteSpace(configuracion[EnvioDeCodigoPorCorreo.ClaveHost]))
            services.AddSingleton<IEnvioDeCodigo, EnvioDeCodigoNoDisponible>();
        else
            services.AddSingleton<IEnvioDeCodigo, EnvioDeCodigoPorCorreo>();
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
                    "ADMINISTRACION_EVENTOS_CLIENT_ID", "ADMINISTRACION_EVENTOS_CLIENT_SECRET",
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
                new PostgreSqlStorageOptions { SchemaName = "hangfire_administracion" }));
        services.AddHangfireServer();
        services.AddHostedService<RegistroDeTrabajosRecurrentes>();
    }
}

/// <summary>Al arrancar, programa los trabajos recurrentes del servicio (outbox y bandeja de entrada cada minuto).</summary>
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
        _trabajos.AddOrUpdate<TrabajoTraducirEventosDeIdentidad>(
            TrabajoTraducirEventosDeIdentidad.Id, t => t.Ejecutar(CancellationToken.None), Cron.Minutely());

        // HU-78: los periodos cambian a la medianoche de la Fundación, no a la del servidor.
        var enLaFundacion = new RecurringJobOptions { TimeZone = FechaDeLaFundacion.ZonaDesde(_configuracion) };
        _trabajos.AddOrUpdate<TrabajoCambiarPeriodoSegunFecha>(
            TrabajoCambiarPeriodoSegunFecha.Id, t => t.Ejecutar(CancellationToken.None), "5 0 * * *", enLaFundacion);
        _trabajos.AddOrUpdate<TrabajoVerificarPeriodoSiguiente>(
            TrabajoVerificarPeriodoSiguiente.Id, t => t.Ejecutar(CancellationToken.None), "0 8 * * *", enLaFundacion);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
