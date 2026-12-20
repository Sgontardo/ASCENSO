using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Infrastructure.Integracion;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Infrastructure.Seguimiento;

public static class SeguimientoExtensions
{
    public const string ClaveUrl = "SEGUIMIENTO_URL";
    public const string ClaveSimulado = "SEGUIMIENTO_SIMULADO";
    public const string ClaveTimeoutMs = "SEGUIMIENTO_TIMEOUT_MS";
    public const int TimeoutPorDefectoMs = 5000;

    /// <summary>Registra IConsultaEstadoBeca. Fuera de Development, el simulado o la falta de URL impiden arrancar (D-A2-08).</summary>
    public static IServiceCollection AgregarConsultaEstadoBeca(
        this IServiceCollection services, IConfiguration configuracion, bool esDesarrollo)
    {
        var simulado = configuracion.LeerBooleano(ClaveSimulado);
        var url = configuracion[ClaveUrl];

        if (simulado)
        {
            if (!esDesarrollo)
                throw new InvalidOperationException(
                    $"{ClaveSimulado} solo está permitido en Development: el estado de la beca no puede simularse en producción.");
            return AgregarSimulado(services);
        }

        if (string.IsNullOrWhiteSpace(url))
        {
            if (!esDesarrollo)
                throw new InvalidOperationException(
                    $"Falta {ClaveUrl}: sin Seguimiento no se puede verificar el estado de la beca.");
            return AgregarSimulado(services);
        }

        // La barra final evita que un prefijo (http://gw/seguimiento) se pierda al combinar rutas.
        var normalizada = url.EndsWith('/') ? url : url + "/";
        if (!Uri.TryCreate(normalizada, UriKind.Absolute, out var baseUri)
            || (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException($"{ClaveUrl} no es una URL http(s) válida.");

        var timeoutMs = configuracion.GetValue<int?>(ClaveTimeoutMs) ?? TimeoutPorDefectoMs;
        if (timeoutMs <= 0)
            throw new InvalidOperationException($"{ClaveTimeoutMs} debe ser un número positivo en milisegundos.");

        services.AgregarProveedorDeTokenDeServicio(configuracion);
        services.AddHttpClient<IConsultaEstadoBeca, ConsultaEstadoBecaSeguimiento>(http =>
        {
            http.BaseAddress = baseUri;
            http.Timeout = TimeSpan.FromMilliseconds(timeoutMs); // consulta de lectura con espera corta y sin reintentos
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
        .AddHttpMessageHandler(sp => new Seguridad.ManejadorTokenDeServicio(
            sp.GetRequiredService<Seguridad.ProveedorDeTokenDeServicio>(),
            configuracion,
            "DESEMBOLSOS_SEGUIMIENTO_CLIENT_ID",
            "DESEMBOLSOS_SEGUIMIENTO_CLIENT_SECRET"));
        return services;
    }

    private static IServiceCollection AgregarSimulado(IServiceCollection services)
    {
        services.AddScoped<IConsultaEstadoBeca, ConsultaEstadoBecaSimulada>();
        return services;
    }
}
