using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Ciclos;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Ascenso.Evaluacion.Infrastructure.Identidad;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Infrastructure.Postulaciones;
using Ascenso.Evaluacion.Infrastructure.Programas;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ascenso.Evaluacion.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Destino HTTP de los eventos de integración (Área 6); respaldo retrocompatible de <c>EVENTOS_DESTINOS</c>.</summary>
    public const string ClaveDestinoDeEventos = "EVALUACION_EVENTOS_DESTINO_URL";

    /// <summary>Clave de configuración de la URL base del ciclo de postulación del Área 1 (HU-03).</summary>
    public const string ClaveCatalogoDeCiclos = "AREA1_CICLOS_URL";

    /// <summary>Clave de configuración de la URL base de las postulaciones del Área 1 (HU-16).</summary>
    public const string ClaveCatalogoDePostulaciones = "AREA1_POSTULACIONES_URL";

    /// <summary>Clave de configuración de la URL base de los expedientes del Área 1 (HU-17).</summary>
    public const string ClaveConsultaDeExpediente = "AREA1_EXPEDIENTES_URL";

    /// <summary>Clave de configuración de la URL base de condiciones de otorgamiento del Área 3 (HU-20).</summary>
    public const string ClaveCondicionesDelPrograma = "AREA3_PROGRAMAS_URL";

    /// <summary>Clave de configuración de la URL base de conflictos del Coordinador del Área 7 (HU-22).</summary>
    public const string ClaveConflictosDelCoordinador = "AREA7_CONFLICTOS_URL";

    /// <summary>Clave que habilita el servidor de Hangfire y el trabajo recurrente del outbox.</summary>
    public const string ClaveHangfireHabilitado = "Hangfire:Habilitado";

    /// <summary>
    /// Registra los adaptadores del servicio: PostgreSQL (EF Core), repositorios, lado de lectura, unidad de
    /// trabajo con bitácora y outbox, despachador del outbox (Hangfire), contexto de ejecución y reloj.
    /// </summary>
    public static IServiceCollection AgregarInfraestructura(this IServiceCollection services, IConfiguration configuracion)
    {
        var cadena = CadenaDeConexion.Desde(configuracion);

        services.AddDbContext<EvaluacionDbContext>(opciones => opciones
            .UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__historial_migraciones", EvaluacionDbContext.Esquema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IComiteEvaluadorRepository, ComiteEvaluadorRepository>();
        services.AddScoped<IEvaluacionRepository, EvaluacionRepository>();
        services.AddScoped<ICicloDeEvaluacionRepository, CicloDeEvaluacionRepository>();
        services.AddScoped<IRankingRepository, RankingRepository>();
        services.AddScoped<IListaDeEsperaRepository, ListaDeEsperaRepository>();
        services.AddScoped<ILecturaDelComite, LecturaDelComite>();
        services.AddScoped<ILecturaDeEvaluaciones, LecturaDeEvaluaciones>();
        services.AddScoped<ILecturaDeRubricas, LecturaDeRubricas>();
        services.AddScoped<ILecturaDeAsignaciones, LecturaDeAsignaciones>();
        services.AddScoped<ILecturaDeRevision, LecturaDeRevision>();
        services.AddScoped<ILecturaDeRanking, LecturaDeRanking>();
        services.AddScoped<ILecturaDeListaDeEspera, LecturaDeListaDeEspera>();
        services.AddScoped<ILecturaDeAuditoria, LecturaDeAuditoria>();
        services.AddScoped<IRegistroDeEventosProcesados, RegistroDeEventosProcesados>();
        services.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();

        services.AddScoped<ContextoDeEjecucion>();
        services.AddScoped<IUsuarioActual>(sp => sp.GetRequiredService<ContextoDeEjecucion>());
        services.AddScoped<ICorrelacion>(sp => sp.GetRequiredService<ContextoDeEjecucion>());
        services.AddSingleton<IReloj, RelojDelSistema>();
        services.AddSingleton<SerializadorDeEventos>();

        AgregarMensajeria(services, configuracion, cadena);
        AgregarAutorizacion(services, configuracion);
        AgregarDirectorioDeEvaluadores(services, configuracion);
        services.AddTransient(sp => new AutenticacionDePostulaciones(sp.GetRequiredService<IHttpClientFactory>(), configuracion));
        services.AddHttpClient(AutenticacionDeServicio.ClienteIdentidad)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        AgregarCatalogoDeCiclos(services, configuracion);
        AgregarCatalogoDePostulaciones(services, configuracion);
        AgregarConsultaDeExpediente(services, configuracion);
        AgregarCondicionesDelPrograma(services, configuracion);
        AgregarConflictosDelCoordinador(services, configuracion);

        return services;
    }

    /// <summary>
    /// Autorización dinámica (HU-76/HU-77): simulado solo si se pide explícitamente (la API lo permite únicamente
    /// en Development), HTTP si existe AREA7_AUTORIZACION_URL y, si ninguno está definido, fail-closed 503 en
    /// tiempo de solicitud sin lanzar al construir DI.
    /// </summary>
    private static void AgregarAutorizacion(IServiceCollection services, IConfiguration configuracion)
    {
        if (configuracion.GetValue<bool>(AutorizacionSimulada.ClaveUsar))
        {
            services.AddHttpContextAccessor();
            services.AddSingleton<AutorizacionSimulada>();
            services.AddSingleton<IAutorizacion>(sp => sp.GetRequiredService<AutorizacionSimulada>());
            return;
        }

        var url = configuracion[AutorizacionHttp.ClaveUrl];
        if (!string.IsNullOrWhiteSpace(url))
        {
            var cliente = services.AddHttpClient(AutorizacionHttp.NombreCliente, http =>
                {
                    http.BaseAddress = new Uri(url.TrimEnd('/') + "/");
                    http.Timeout = TimeSpan.FromSeconds(5);
                })
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

            if (AutenticacionDeServicio.TieneCredenciales(
                    configuracion, AutenticacionDeServicio.PrefijoServicioAdministracion))
                cliente.AddHttpMessageHandler(sp => new AutenticacionDeServicioHandler(
                    sp.GetRequiredService<IHttpClientFactory>(), configuracion,
                    AutenticacionDeServicio.PrefijoServicioAdministracion, "Administracion"));

            services.AddScoped<IAutorizacion>(sp => new AutorizacionHttp(
                sp.GetRequiredService<IHttpClientFactory>().CreateClient(AutorizacionHttp.NombreCliente),
                configuracion,
                sp.GetService<IHostEnvironment>(),
                sp.GetService<IUsuarioActual>(),
                sp.GetService<ILogger<AutorizacionHttp>>()));
            return;
        }

        services.AddSingleton<IAutorizacion, AutorizacionNoDisponible>();
    }

    /// <summary>
    /// Keycloak (Área 7) si está configurado; el simulado solo si se pide explícitamente
    /// (la API lo permite únicamente en Development). Sin ninguno de los dos, el servicio no arranca (D-A2-08).
    /// </summary>
    private static void AgregarDirectorioDeEvaluadores(IServiceCollection services, IConfiguration configuracion)
    {
        if (configuracion.GetValue<bool>(DirectorioDeEvaluadoresSimulado.ClaveUsar))
        {
            services.AddSingleton<IDirectorioDeEvaluadores>(DirectorioDeEvaluadoresSimulado.Desde(configuracion));
            return;
        }

        var keycloak = OpcionesKeycloak.Desde(configuracion) ?? throw new InvalidOperationException(
            "Falta la configuración de Keycloak (KEYCLOAK_URL, KEYCLOAK_REALM, KEYCLOAK_CLIENT_ID, " +
            "KEYCLOAK_CLIENT_SECRET). Solo en desarrollo puede usarse Keycloak:UsarDirectorioSimulado=true.");
        services.AddSingleton(keycloak);
        services.AddHttpClient<IDirectorioDeEvaluadores, DirectorioDeEvaluadoresKeycloak>();
    }

    /// <summary>
    /// Ciclo de postulación del Área 1 por HTTP si está configurado; el simulado solo si se pide explícitamente
    /// (la API lo permite únicamente en Development). Sin ninguno de los dos, el servicio no arranca (D-A2-08).
    /// </summary>
    private static void AgregarCatalogoDeCiclos(IServiceCollection services, IConfiguration configuracion)
    {
        if (configuracion.GetValue<bool>(CatalogoDeCiclosSimulado.ClaveUsar))
        {
            services.AddSingleton<ICatalogoDeCiclos>(CatalogoDeCiclosSimulado.Desde(configuracion));
            services.AddSingleton<ICoordinacionDeEmision, CoordinacionDeEmisionSimulada>();
            return;
        }

        var url = configuracion[ClaveCatalogoDeCiclos];
        if (string.IsNullOrWhiteSpace(url))
            throw new InvalidOperationException(
                $"Falta la variable de entorno {ClaveCatalogoDeCiclos} con la URL del ciclo de postulación del Área 1 " +
                $"(ver .env.example). Solo en desarrollo puede usarse {CatalogoDeCiclosSimulado.ClaveUsar}=true.");

        services.AddHttpClient<ICatalogoDeCiclos, CatalogoDeCiclosHttp>(http =>
            http.BaseAddress = new Uri(url.TrimEnd('/') + "/"))
            .AddHttpMessageHandler<AutenticacionDePostulaciones>();
        services.AddHttpClient<ICoordinacionDeEmision, CoordinacionDeEmisionHttp>(http =>
            {
                http.BaseAddress = new Uri(url.TrimEnd('/') + "/");
                http.Timeout = TimeSpan.FromSeconds(10);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler<AutenticacionDePostulaciones>();
        services.AddHttpClient<ProyectarResultadosHttp>(http =>
            {
                http.BaseAddress = new Uri(url.TrimEnd('/') + "/");
                http.Timeout = TimeSpan.FromSeconds(10);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler<AutenticacionDePostulaciones>();
        services.AddTransient<IManejadorDeEvento<RankingEmitido>>(sp => sp.GetRequiredService<ProyectarResultadosHttp>());
        services.AddTransient<IManejadorDeEvento<PostulacionRechazada>>(sp => sp.GetRequiredService<ProyectarResultadosHttp>());
        services.AddTransient<IManejadorDeEvento<ConflictoDeInteresDeclarado>>(sp => sp.GetRequiredService<ProyectarResultadosHttp>());
    }

    /// <summary>
    /// Postulaciones En evaluación del Área 1 por HTTP si está configurado; el simulado solo si se pide explícitamente
    /// (la API lo permite únicamente en Development). Sin ninguno de los dos, el servicio no arranca (D-A2-08).
    /// </summary>
    private static void AgregarCatalogoDePostulaciones(IServiceCollection services, IConfiguration configuracion)
    {
        if (configuracion.GetValue<bool>(CatalogoDePostulacionesSimulado.ClaveUsar))
        {
            services.AddSingleton<ICatalogoDePostulaciones>(CatalogoDePostulacionesSimulado.Desde(configuracion));
            return;
        }

        var url = configuracion[ClaveCatalogoDePostulaciones];
        if (string.IsNullOrWhiteSpace(url))
            throw new InvalidOperationException(
                $"Falta la variable de entorno {ClaveCatalogoDePostulaciones} con la URL de las postulaciones del Área 1 " +
                $"(ver .env.example). Solo en desarrollo puede usarse {CatalogoDePostulacionesSimulado.ClaveUsar}=true.");

        services.AddHttpClient<ICatalogoDePostulaciones, CatalogoDePostulacionesHttp>(http =>
            http.BaseAddress = new Uri(url.TrimEnd('/') + "/"))
            .AddHttpMessageHandler<AutenticacionDePostulaciones>();
    }

    /// <summary>
    /// Expedientes del Área 1 por HTTP si está configurado; el simulado solo si se pide explícitamente (la API lo
    /// permite únicamente en Development). Sin ninguno de los dos, el servicio no arranca (D-A2-08).
    /// </summary>
    private static void AgregarConsultaDeExpediente(IServiceCollection services, IConfiguration configuracion)
    {
        if (configuracion.GetValue<bool>(ConsultaDeExpedienteSimulada.ClaveUsar))
        {
            services.AddSingleton<IConsultaDeExpediente>(ConsultaDeExpedienteSimulada.Desde(configuracion));
            return;
        }

        var url = configuracion[ClaveConsultaDeExpediente];
        if (string.IsNullOrWhiteSpace(url))
            throw new InvalidOperationException(
                $"Falta la variable de entorno {ClaveConsultaDeExpediente} con la URL de los expedientes del Área 1 " +
                $"(ver .env.example). Solo en desarrollo puede usarse {ConsultaDeExpedienteSimulada.ClaveUsar}=true.");

        services.AddHttpClient<IConsultaDeExpediente, ConsultaDeExpedienteHttp>(http =>
            http.BaseAddress = new Uri(url.TrimEnd('/') + "/"))
            .AddHttpMessageHandler<AutenticacionDePostulaciones>();
    }

    private static void AgregarCondicionesDelPrograma(IServiceCollection services, IConfiguration configuracion)
    {
        if (configuracion.GetValue<bool>(CondicionesDelProgramaSimulado.ClaveUsar))
        {
            services.AddSingleton<ICondicionesDelPrograma>(CondicionesDelProgramaSimulado.Desde(configuracion));
            return;
        }

        var url = configuracion[ClaveCondicionesDelPrograma];
        if (string.IsNullOrWhiteSpace(url))
            throw new InvalidOperationException(
                $"Falta la variable de entorno {ClaveCondicionesDelPrograma} con la URL de condiciones de otorgamiento del Área 3 " +
                $"(ver .env.example). Solo en desarrollo puede usarse {CondicionesDelProgramaSimulado.ClaveUsar}=true.");

        var clienteDeCondiciones = services.AddHttpClient<ICondicionesDelPrograma, CondicionesDelProgramaHttp>(http =>
            http.BaseAddress = new Uri(url.TrimEnd('/') + "/"));

        // HU-20 (RF-09, RF-37): el Área 3 exige el rol Integracion; solo se adjunta el handler cuando hay credenciales.
        if (AutenticacionDeServicio.TieneCredenciales(configuracion, AutenticacionDeServicio.PrefijoServicioProgramas))
            clienteDeCondiciones.AddHttpMessageHandler(sp => new AutenticacionDeServicioHandler(
                sp.GetRequiredService<IHttpClientFactory>(), configuracion,
                AutenticacionDeServicio.PrefijoServicioProgramas, "Programas"));
    }

    /// <summary>
    /// Conflictos del Coordinador del Área 7 (HU-22): HTTP si está configurado; el simulado solo si se pide
    /// explícitamente (la API lo permite únicamente en Development). Sin ninguno de los dos, el servicio no arranca
    /// (D-A2-08, fallo cerrado).
    /// </summary>
    private static void AgregarConflictosDelCoordinador(IServiceCollection services, IConfiguration configuracion)
    {
        if (configuracion.GetValue<bool>(ConflictosDelCoordinadorSimulado.ClaveUsar))
        {
            services.AddSingleton<IConflictosDelCoordinador>(ConflictosDelCoordinadorSimulado.Desde(configuracion));
            return;
        }

        var url = configuracion[ClaveConflictosDelCoordinador];
        if (string.IsNullOrWhiteSpace(url))
            throw new InvalidOperationException(
                $"Falta la variable de entorno {ClaveConflictosDelCoordinador} con la URL de conflictos del Coordinador del Área 7 " +
                $"(ver .env.example). Solo en desarrollo puede usarse {ConflictosDelCoordinadorSimulado.ClaveUsar}=true.");

        var clienteConflictos = services.AddHttpClient<IConflictosDelCoordinador, ConflictosDelCoordinadorHttp>(http =>
                http.BaseAddress = new Uri(url.TrimEnd('/') + "/"))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        if (AutenticacionDeServicio.TieneCredenciales(configuracion, AutenticacionDeServicio.PrefijoServicioAdministracion))
            clienteConflictos.AddHttpMessageHandler(sp => new AutenticacionDeServicioHandler(
                sp.GetRequiredService<IHttpClientFactory>(), configuracion,
                AutenticacionDeServicio.PrefijoServicioAdministracion, "Administracion"));
    }

    private static void AgregarMensajeria(IServiceCollection services, IConfiguration configuracion, string cadena)
    {
        services.AddSingleton<DespachadorDeOutbox>();
        services.AddTransient<TrabajoDespacharOutbox>();
        services.AddTransient<TrabajoAlertarRevisionesVencidas>();
        services.AddTransient<TrabajoAlertarEvaluacionesAdicionalesVencidas>();
        services.AddTransient<TrabajoCerrarListasDeEsperaVencidas>();
        services.AddScoped<IEjecutorDeCierreDeListaDeEspera, EjecutorDeCierreDeListaDeEspera>();

        // HU-17/HU-20/HU-24 (RF-08, RF-09, RF-10, RF-37): los eventos de otorgamiento viajan con JWT al Área 3 y
        // se excluyen de EVENTOS_DESTINOS para no entregarlos dos veces (una autenticada y otra anónima).
        var destinoProgramas = PublicadorDeEventosAutenticados.DestinoDesde(configuracion);
        var destinoBitacora = PublicadorDeIntegracionHttp.DestinoBitacoraDesde(configuracion);
        var destinos = PublicadorDeIntegracionHttp.DestinosDesde(configuracion);
        if (destinoProgramas is not null)
            destinos = destinos
                .Where(destino => !PublicadorDeEventosAutenticados.EsDestinoAutenticado(destino, destinoProgramas))
                .ToArray();

        services.AddHttpClient();
        if (destinoProgramas is not null)
            services.AddHttpClient(PublicadorDeEventosAutenticados.Cliente, http => http.Timeout = TimeSpan.FromSeconds(10))
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

        var clientePublicador = services.AddHttpClient(nameof(PublicadorDeIntegracionHttp),
                http => http.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        if (AutenticacionDeServicio.TieneCredenciales(configuracion, AutenticacionDeServicio.PrefijoServicioEventos))
            clientePublicador.AddHttpMessageHandler(sp => new AutenticacionDeServicioHandler(
                sp.GetRequiredService<IHttpClientFactory>(), configuracion,
                AutenticacionDeServicio.PrefijoServicioEventos, "Eventos"));

        services.AddScoped<IPublicadorDeIntegracion>(proveedor =>
        {
            var clientes = proveedor.GetRequiredService<IHttpClientFactory>();
            IPublicadorDeIntegracion publicador = destinos.Count == 0 && destinoBitacora is null
                ? new PublicadorDeIntegracionEnLog(proveedor.GetRequiredService<ILogger<PublicadorDeIntegracionEnLog>>())
                : new PublicadorDeIntegracionHttp(
                    clientes.CreateClient(nameof(PublicadorDeIntegracionHttp)), destinos, proveedor.GetRequiredService<IServiceScopeFactory>(),
                    destinoBitacora);
            return destinoProgramas is null
                ? publicador
                : new PublicadorDeEventosAutenticados(publicador, clientes, configuracion, destinoProgramas);
        });

        if (!configuracion.GetValue<bool>(ClaveHangfireHabilitado))
            return;

        services.AddHangfire(hangfire => hangfire
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(
                opciones => opciones.UseNpgsqlConnection(cadena),
                new PostgreSqlStorageOptions { SchemaName = "hangfire_evaluacion" }));
        services.AddHangfireServer();
        services.AddHostedService<RegistroDeTrabajosRecurrentes>();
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
        _trabajos.AddOrUpdate<TrabajoAlertarRevisionesVencidas>(
            TrabajoAlertarRevisionesVencidas.Id, t => t.Ejecutar(CancellationToken.None), Cron.Hourly());
        _trabajos.AddOrUpdate<TrabajoAlertarEvaluacionesAdicionalesVencidas>(
            TrabajoAlertarEvaluacionesAdicionalesVencidas.Id, t => t.Ejecutar(CancellationToken.None), Cron.Hourly());
        _trabajos.AddOrUpdate<TrabajoCerrarListasDeEsperaVencidas>(
            TrabajoCerrarListasDeEsperaVencidas.Id, t => t.Ejecutar(CancellationToken.None), Cron.Hourly());
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
