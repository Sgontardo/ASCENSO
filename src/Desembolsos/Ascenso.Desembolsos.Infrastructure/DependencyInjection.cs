using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Revisiones;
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

namespace Ascenso.Desembolsos.Infrastructure;

public static class DependencyInjection
{
    public const string ClaveRutaDeClaves = "DESEMBOLSOS_CLAVES_RUTA";

    public static IServiceCollection AgregarInfraestructura(
        this IServiceCollection services, IConfiguration configuracion, bool esDesarrollo)
    {
        var cadena = CadenaDeConexion.Desde(configuracion);

        services.AddDbContext<DesembolsosDbContext>(o => o.ConfigurarDesembolsos(cadena));
        services.AddScoped<RegistroDeAgregados>();
        services.AddScoped<RevisionesDeSuspensionRepository>();
        services.AddScoped<IRevisionDeSuspensionRepository>(sp => sp.GetRequiredService<RevisionesDeSuspensionRepository>());
        services.AddScoped<IRevisionesDeSuspensionQueries>(sp => sp.GetRequiredService<RevisionesDeSuspensionRepository>());
        services.AddScoped<IAlertasDeRevisionRepository>(sp => sp.GetRequiredService<RevisionesDeSuspensionRepository>());
        services.AddScoped<IDatosDePagoRepository, DatosDePagoRepository>();
        services.AddScoped<IDatosDePagoQueries, DatosDePagoQueries>();
        services.AddScoped<Ascenso.Desembolsos.Application.Calendario.ProcesadorDeSuspensiones>();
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
        services.AddScoped<IConciliacionDePagosRepository, ConciliacionDePagosRepository>();
        services.AddScoped<IBecasParaPagosRepository, BecasParaPagosRepository>();
        services.AddScoped<IEventosProcesados, EventosProcesadosRepository>();
        services.AddSingleton<BecaEventosAdapter>();
        services.AddScoped<IReglasDeCuentaPorBanco, ReglasDeCuentaPorBanco>();
        services.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
        services.AddSingleton<IReloj, RelojDelSistema>();
        services.AgregarTrabajosDeRevision(configuracion, esDesarrollo);

        // Si se pierden las claves, los números de cuenta cifrados no se pueden recuperar.
        var claves = services.AddDataProtection().SetApplicationName("Ascenso.Desembolsos");
        var ruta = configuracion[ClaveRutaDeClaves];
        if (!string.IsNullOrWhiteSpace(ruta))
            claves.PersistKeysToFileSystem(new DirectoryInfo(ruta));
        else if (!esDesarrollo)
            throw new InvalidOperationException(
                $"Falta {ClaveRutaDeClaves}: sin claves persistentes los datos de pago cifrados se perderían al reiniciar.");
        services.AddSingleton<IProtectorDeDatos, ProtectorDeDatos>();
        services.AddScoped<IRegistroDeSeguridad, RegistroDeSeguridad>();

        services.AgregarConsultaEstadoBeca(configuracion, esDesarrollo);
        services.AgregarBecaOtorgadaPort(configuracion, esDesarrollo);
        services.AgregarConsultaDePeriodo(configuracion, esDesarrollo);
        services.AgregarDatosDePagoDelConvenio(configuracion, esDesarrollo);
        services.AddScoped<IAvisosAlBecario, AvisosAlBecario>();
        services.AgregarServicioOtp(configuracion, esDesarrollo);
        services.AgregarMensajeria(configuracion, cadena);
        return services;
    }
}
