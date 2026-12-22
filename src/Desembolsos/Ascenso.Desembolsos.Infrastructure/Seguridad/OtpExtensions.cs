using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Infrastructure.Integracion;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Infrastructure.Seguridad;

public static class OtpExtensions
{
    public const string ClaveUrl = "IDENTIDAD_URL";
    public const string ClaveSimulado = "IDENTIDAD_SIMULADO";

    /// <summary>Fuera de Development, el simulado o la falta de URL impiden arrancar (D-A2-08).</summary>
    public static IServiceCollection AgregarServicioOtp(
        this IServiceCollection services, IConfiguration configuracion, bool esDesarrollo)
    {
        var simulado = configuracion.LeerBooleano(ClaveSimulado);
        var url = configuracion[ClaveUrl];

        if (simulado)
        {
            if (!esDesarrollo)
                throw new InvalidOperationException(
                    $"{ClaveSimulado} solo está permitido en Development: el OTP no puede simularse en producción.");
            return AgregarSimulado(services);
        }

        if (string.IsNullOrWhiteSpace(url))
        {
            if (!esDesarrollo)
                throw new InvalidOperationException(
                    $"Falta {ClaveUrl}: sin Identidad no se pueden verificar las operaciones sensibles.");
            return AgregarSimulado(services);
        }

        var normalizada = url.EndsWith('/') ? url : url + "/";
        if (!Uri.TryCreate(normalizada, UriKind.Absolute, out var baseUri)
            || (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException($"{ClaveUrl} no es una URL http(s) válida.");

        services.AgregarProveedorDeTokenDeServicio(configuracion);
        services.AddHttpClient<IServicioOtp, ServicioOtpIdentidad>(http =>
        {
            http.BaseAddress = baseUri;
            http.Timeout = TimeSpan.FromSeconds(5);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
        .AddHttpMessageHandler(sp => new ManejadorTokenDeServicio(
            sp.GetRequiredService<ProveedorDeTokenDeServicio>(),
            configuracion,
            "DESEMBOLSOS_IDENTIDAD_CLIENT_ID",
            "DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET"));
        return services;
    }

    private static IServiceCollection AgregarSimulado(IServiceCollection services)
    {
        services.AddSingleton<AlmacenDeOtpSimulado>();
        services.AddScoped<IServicioOtp, ServicioOtpSimulado>();
        return services;
    }
}
