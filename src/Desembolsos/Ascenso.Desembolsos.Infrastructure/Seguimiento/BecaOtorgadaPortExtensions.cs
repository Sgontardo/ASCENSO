using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Infrastructure.Integracion;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Infrastructure.Seguimiento;

public static class BecaOtorgadaPortExtensions
{
    /// <summary>Misma configuración que IConsultaEstadoBeca: SEGUIMIENTO_URL y SEGUIMIENTO_SIMULADO.</summary>
    public static IServiceCollection AgregarBecaOtorgadaPort(
        this IServiceCollection services, IConfiguration configuracion, bool esDesarrollo)
    {
        var simulado = configuracion.LeerBooleano(SeguimientoExtensions.ClaveSimulado);
        var url = configuracion[SeguimientoExtensions.ClaveUrl];

        if (simulado && !esDesarrollo)
            throw new InvalidOperationException(
                $"{SeguimientoExtensions.ClaveSimulado} solo está permitido en Development.");

        if (simulado || string.IsNullOrWhiteSpace(url))
        {
            if (!simulado && !esDesarrollo)
                throw new InvalidOperationException(
                    $"Falta {SeguimientoExtensions.ClaveUrl}: sin Seguimiento no hay respaldo de la beca.");
            services.AddScoped<IBecaOtorgadaPort, BecaOtorgadaPortSimulado>();
            return services;
        }

        var baseUri = UrlsDeServicios.BaseHttp(SeguimientoExtensions.ClaveUrl, url);
        services.AgregarProveedorDeTokenDeServicio(configuracion);
        services.AddHttpClient<IBecaOtorgadaPort, BecaOtorgadaPortAdapter>(http =>
        {
            http.BaseAddress = baseUri;
            http.Timeout = TimeSpan.FromSeconds(5);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
        .AddHttpMessageHandler(sp => new Seguridad.ManejadorTokenDeServicio(
            sp.GetRequiredService<Seguridad.ProveedorDeTokenDeServicio>(),
            configuracion,
            "DESEMBOLSOS_SEGUIMIENTO_CLIENT_ID",
            "DESEMBOLSOS_SEGUIMIENTO_CLIENT_SECRET"));
        return services;
    }
}
