using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Integracion;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Infrastructure.Programas;

/// <summary>
/// ACL hacia Programas (Área 3) para resolver la cuenta bancaria enmascarada del convenio de una universidad aliada.
/// Contrato provisional (ver design.md): GET api/programas/universidades/{universidadId}. Falla cerrado ante cualquier error.
/// </summary>
public sealed class DatosDePagoDelConvenioAdapter : IDatosDePagoDelConvenioPort
{
    public static readonly Error ServicioNoDisponible =
        new("Convenio.ServicioNoDisponible", "No se pudieron consultar los datos de pago del convenio en Programas.");

    public static readonly Error SinDatosDePago =
        new("Convenio.SinDatosDePago", "La universidad aliada no tiene convenio vigente con datos de pago registrados.");

    private readonly HttpClient _http;

    public DatosDePagoDelConvenioAdapter(HttpClient http) => _http = http;

    public async Task<Result<DatosDePagoDelConvenio>> ObtenerAsync(UniversidadId universidadId, CancellationToken ct)
    {
        try
        {
            using var respuesta = await _http.GetAsync($"api/programas/universidades/{universidadId.Valor}", ct);
            if (respuesta.StatusCode == HttpStatusCode.NotFound)
                return Result.Fallo<DatosDePagoDelConvenio>(SinDatosDePago);
            if (!respuesta.IsSuccessStatusCode)
                return Result.Fallo<DatosDePagoDelConvenio>(ServicioNoDisponible);

            var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaDeUniversidad>(ct);
            if (cuerpo?.Disponible == false)
                return Result.Fallo<DatosDePagoDelConvenio>(SinDatosDePago);

            var banco = cuerpo?.DatosBancarios?.Banco ?? cuerpo?.Banco;
            var cuenta = cuerpo?.DatosBancarios?.CuentaEnmascarada ?? cuerpo?.CuentaEnmascarada;

            if (string.IsNullOrWhiteSpace(banco) || string.IsNullOrWhiteSpace(cuenta))
                return Result.Fallo<DatosDePagoDelConvenio>(SinDatosDePago);

            return Result.Exito(new DatosDePagoDelConvenio(universidadId, banco.Trim(), cuenta.Trim()));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException)
        {
            return Result.Fallo<DatosDePagoDelConvenio>(ServicioNoDisponible);
        }
    }

    private sealed record RespuestaDeUniversidad(
        DatosBancariosJson? DatosBancarios, string? Banco, string? CuentaEnmascarada, bool? Disponible = null);

    private sealed record DatosBancariosJson(string? Banco, string? CuentaEnmascarada);
}

/// <summary>SOLO Development y pruebas. Fuera de Development el arranque lo rechaza.</summary>
public sealed class DatosDePagoDelConvenioSimulado : IDatosDePagoDelConvenioPort
{
    public Task<Result<DatosDePagoDelConvenio>> ObtenerAsync(UniversidadId universidadId, CancellationToken ct) =>
        Task.FromResult(Result.Exito(new DatosDePagoDelConvenio(universidadId, "Banco Uno", "**** 0000")));
}

public static class DatosDePagoDelConvenioExtensions
{
    public const string ClaveUrl = "AREA3_PROGRAMAS_URL";
    public const string ClaveSimulado = "AREA3_PROGRAMAS_SIMULADO";

    public static IServiceCollection AgregarDatosDePagoDelConvenio(
        this IServiceCollection services, IConfiguration configuracion, bool esDesarrollo)
    {
        var simulado = configuracion.LeerBooleano(ClaveSimulado);
        var url = configuracion[ClaveUrl];

        if (simulado && !esDesarrollo)
            throw new InvalidOperationException($"{ClaveSimulado} solo está permitido en Development.");

        if (simulado || string.IsNullOrWhiteSpace(url))
        {
            if (!simulado && !esDesarrollo)
                throw new InvalidOperationException(
                    $"Falta {ClaveUrl}: sin Programas no se pueden consultar los datos bancarios del convenio.");
            services.AddScoped<IDatosDePagoDelConvenioPort, DatosDePagoDelConvenioSimulado>();
            return services;
        }

        var baseUri = UrlsDeServicios.BaseHttp(ClaveUrl, url);
        services.AgregarProveedorDeTokenDeServicio(configuracion);
        services.AddHttpClient<IDatosDePagoDelConvenioPort, DatosDePagoDelConvenioAdapter>(http =>
        {
            http.BaseAddress = baseUri;
            http.Timeout = TimeSpan.FromSeconds(5);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
        .AddHttpMessageHandler(sp => new Seguridad.ManejadorTokenDeServicio(
            sp.GetRequiredService<Seguridad.ProveedorDeTokenDeServicio>(),
            configuracion,
            "DESEMBOLSOS_PROGRAMAS_CLIENT_ID",
            "DESEMBOLSOS_PROGRAMAS_CLIENT_SECRET"));
        return services;
    }
}
