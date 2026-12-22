using System.Security.Cryptography.X509Certificates;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Auditoria;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Infrastructure.Auditoria;
using Ascenso.Desembolsos.Infrastructure.Calendario;
using Ascenso.Desembolsos.Infrastructure.Eventos;
using Ascenso.Desembolsos.Infrastructure.Mensajeria;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Infrastructure.Programas;
using Ascenso.Desembolsos.Infrastructure.Revisiones;
using Ascenso.Desembolsos.Infrastructure.Seguimiento;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Ascenso.Desembolsos.Infrastructure.Tiempo;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ascenso.Desembolsos.Application.ReportesFinancieros;
using Ascenso.Desembolsos.Infrastructure.Integracion;
using Ascenso.Desembolsos.Infrastructure.ReportesFinancieros;

namespace Ascenso.Desembolsos.Infrastructure;

public static class DependencyInjection
{
    public const string ClaveRutaDeClaves = "DESEMBOLSOS_CLAVES_RUTA";

    public static IServiceCollection AgregarInfraestructura(
        this IServiceCollection services, IConfiguration configuracion, bool esDesarrollo)
    {
        var cadena = CadenaDeConexion.Desde(configuracion);
        if (!esDesarrollo && (!string.IsNullOrWhiteSpace(configuracion["DESEMBOLSOS_ALCANCE_SIMULADO"])
            || configuracion.LeerBooleano("DESEMBOLSOS_PRESUPUESTO_SIMULADO")
            || configuracion.LeerBooleano("DESEMBOLSOS_ARCHIVOS_SIMULADOS")))
            throw new InvalidOperationException("Los simuladores de reportes solo se permiten en Development.");

        if (!esDesarrollo)
        {
            _ = UrlsDeServicios.BaseHttp("AREA7_AUTORIZACION_URL", configuracion["AREA7_AUTORIZACION_URL"] ?? "");
            if (string.IsNullOrWhiteSpace(configuracion["FIREBASE_STORAGE_BUCKET"]) ||
                !File.Exists(configuracion["FIREBASE_CREDENTIALS_PATH"]))
                throw new InvalidOperationException("Configure FIREBASE_STORAGE_BUCKET y monte FIREBASE_CREDENTIALS_PATH para HU-50.");
        }

        services.AddDbContext<DesembolsosDbContext>(o => o.ConfigurarDesembolsos(cadena));
        services.AddScoped<RegistroDeAgregados>();
        services.AddScoped<RevisionesDeSuspensionRepository>();
        services.AddScoped<IRevisionDeSuspensionRepository>(sp => sp.GetRequiredService<RevisionesDeSuspensionRepository>());
        services.AddScoped<IRevisionesDeSuspensionQueries>(sp => sp.GetRequiredService<RevisionesDeSuspensionRepository>());
        services.AddScoped<IAlertasDeRevisionRepository>(sp => sp.GetRequiredService<RevisionesDeSuspensionRepository>());
        services.AddScoped<IDatosDePagoRepository, DatosDePagoRepository>();
        services.AddScoped<IDatosDePagoQueries, DatosDePagoQueries>();
        services.AddScoped<Ascenso.Desembolsos.Application.Calendario.ProcesadorDeSuspensiones>();
        services.AddScoped<Ascenso.Desembolsos.Application.Calendario.CancelarDesembolsosDeBecaTerminada>();
        services.AddScoped<IRepositorioDeSuspensiones, RepositorioDeSuspensiones>();
        services.AddScoped<CalendarioDesembolsosRepository>();
        services.AddScoped<ICalendarioDesembolsosRepository>(
            sp => sp.GetRequiredService<CalendarioDesembolsosRepository>());
        services.AddScoped<ICalendarioPorDesembolsoRepository>(
            sp => sp.GetRequiredService<CalendarioDesembolsosRepository>());
        services.AddScoped<CalendarioDeDesembolsosQueries>();
        services.AddScoped<ICalendarioDeDesembolsosQueries>(
            sp => sp.GetRequiredService<CalendarioDeDesembolsosQueries>());
        services.AddScoped<IDesembolsosProgramadosQueries>(
            sp => sp.GetRequiredService<CalendarioDeDesembolsosQueries>());
        services.AddScoped<IDesembolsosPorResolverQueries>(
            sp => sp.GetRequiredService<CalendarioDeDesembolsosQueries>());
        services.AddScoped<IMisDesembolsosQueries, MisDesembolsosQueries>();
        services.AddSingleton<GeneradorComprobanteAuditoriaPdf>();
        services.AddScoped<IComprobanteDeAuditoriaQueries, ComprobanteDeAuditoriaQueries>();
        services.AddScoped<IConciliacionDePagosRepository, ConciliacionDePagosRepository>();
        services.AddScoped<IBecasParaPagosRepository, BecasParaPagosRepository>();
        services.AddScoped<IEventosProcesados, EventosProcesadosRepository>();
        services.AddSingleton<BecaEventosAdapter>();
        services.AddSingleton(new CatalogoBancario(configuracion["DESEMBOLSOS_BANCOS_JSON"], esDesarrollo));
        services.AddScoped<IReglasDeCuentaPorBanco, ReglasDeCuentaPorBanco>();
        services.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
        services.AddSingleton<IReloj, RelojDelSistema>();
        services.AgregarTrabajosDeRevision(configuracion, esDesarrollo);

        // Si se pierden las claves, los números de cuenta cifrados no se pueden recuperar.
        services.AgregarProteccionDeClaves(configuracion, esDesarrollo);
        services.AddSingleton<IProtectorDeDatos, ProtectorDeDatos>();
        services.AddScoped<IRegistroDeSeguridad, RegistroDeSeguridad>();

        services.AgregarConsultaEstadoBeca(configuracion, esDesarrollo);
        services.AgregarBecaOtorgadaPort(configuracion, esDesarrollo);
        services.AgregarConsultaDePeriodo(configuracion, esDesarrollo);
        services.AgregarDatosDePagoDelConvenio(configuracion, esDesarrollo);
        services.AgregarProveedorDeTokenDeServicio(configuracion);
        services.AddScoped<IAvisosAlBecario, AvisosAlBecario>();
        services.AgregarServicioOtp(configuracion, esDesarrollo);
        services.AgregarMensajeria(configuracion, cadena);
        services.AddScoped<DesembolsosLecturaDbContext>();
        services.AddScoped<IReporteFinancieroQueries, ReporteFinancieroQueries>();
        services.AddScoped<IReportes, ReportesRepository>();
        services.AddScoped<IEncoladorDeReportes, EncoladorDeReportes>();
        services.AddScoped<GenerarReporteFinancieroJob>();
        services.AddSingleton<IExportadorDeReporte, ExportadorCsv>();
        services.AddSingleton<IExportadorDeReporte, ExportadorPdf>();
        if (esDesarrollo && configuracion["DESEMBOLSOS_ALCANCE_SIMULADO"] is { Length: > 0 } asignacion)
            services.AddSingleton<IAlcanceDeProgramas>(new AlcanceSimulado(asignacion));
        else
            services.AddHttpClient<IAlcanceDeProgramas, AlcanceDeProgramasHttp>(c => c.Timeout = TimeSpan.FromSeconds(10))
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
                .AddHttpMessageHandler(sp => new ManejadorTokenDeServicio(
                    sp.GetRequiredService<ProveedorDeTokenDeServicio>(),
                    configuracion,
                    "DESEMBOLSOS_IDENTIDAD_CLIENT_ID",
                    "DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET"));
        if (esDesarrollo && configuracion.LeerBooleano("DESEMBOLSOS_PRESUPUESTO_SIMULADO"))
            services.AddSingleton<IPresupuestoProgramaPort, PresupuestoProgramaSimulado>();
        else
            services.AddHttpClient<IPresupuestoProgramaPort, PresupuestoProgramaAdapter>(c => c.Timeout = TimeSpan.FromSeconds(15))
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
                .AddHttpMessageHandler(sp => new ManejadorTokenDeServicio(
                    sp.GetRequiredService<ProveedorDeTokenDeServicio>(),
                    configuracion,
                    "DESEMBOLSOS_PROGRAMAS_CLIENT_ID",
                    "DESEMBOLSOS_PROGRAMAS_CLIENT_SECRET",
                    "DESEMBOLSOS_PROGRAMAS_TOKEN"));
        if (esDesarrollo && configuracion.LeerBooleano("DESEMBOLSOS_ARCHIVOS_SIMULADOS"))
            services.AddSingleton<IAlmacenDeArchivos, AlmacenSimulado>();
        else
            services.AddSingleton<IAlmacenDeArchivos, AlmacenDeArchivosFirebase>();
        return services;
    }

    public static void AgregarProteccionDeClaves(
        this IServiceCollection services, IConfiguration configuracion, bool esDesarrollo)
    {
        var claves = services.AddDataProtection().SetApplicationName("Ascenso.Desembolsos");
        var ruta = configuracion[ClaveRutaDeClaves];
        if (!string.IsNullOrWhiteSpace(ruta))
            claves.PersistKeysToFileSystem(new DirectoryInfo(ruta));
        else if (!esDesarrollo)
            throw new InvalidOperationException(
                $"Falta {ClaveRutaDeClaves}: sin claves persistentes los datos de pago cifrados se perderían al reiniciar.");

        var archivo = configuracion["DESEMBOLSOS_CLAVES_CERTIFICADO_RUTA"];
        var password = configuracion["DESEMBOLSOS_CLAVES_CERTIFICADO_PASSWORD"];
        if (string.IsNullOrWhiteSpace(archivo))
        {
            if (!string.IsNullOrEmpty(password))
                throw new InvalidOperationException("Falta la ruta del certificado de DataProtection.");
            return;
        }

        if (string.IsNullOrWhiteSpace(ruta))
            throw new InvalidOperationException($"Configure {ClaveRutaDeClaves} para usar el certificado.");

        var certificado = new X509Certificate2(archivo, password, X509KeyStorageFlags.EphemeralKeySet);
        using var rsa = certificado.GetRSAPrivateKey();
        if (rsa is null)
            throw new InvalidOperationException("El certificado de DataProtection requiere clave privada RSA.");

        claves.ProtectKeysWithCertificate(certificado);
    }
}
