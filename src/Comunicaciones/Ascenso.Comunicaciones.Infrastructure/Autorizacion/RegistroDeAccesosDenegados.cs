using System.Net.Http.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Microsoft.Extensions.Logging;

namespace Ascenso.Comunicaciones.Infrastructure.Autorizacion;

/// <summary>
/// Informa la denegación al Área 7 (HU-77): <c>POST {AREA7_AUTORIZACION_URL}/internos/autorizacion/accesos-denegados</c>,
/// con el mismo cliente de servicio que consulta el contexto de autorización.
/// </summary>
internal sealed class RegistroDeAccesosDenegadosHttp : IRegistroDeAccesosDenegados
{
    private const string Servicio = "Comunicaciones";
    private readonly HttpClient _http;

    public RegistroDeAccesosDenegadosHttp(HttpClient http) => _http = http;

    public async Task InformarAsync(AccesoDenegadoInformado acceso, CancellationToken ct = default)
    {
        using var respuesta = await _http.PostAsJsonAsync("internos/autorizacion/accesos-denegados",
            new { usuarioId = acceso.Usuario.Valor, operacion = acceso.Operacion, motivo = acceso.Motivo, servicio = Servicio }, ct);
        respuesta.EnsureSuccessStatusCode();
    }
}

/// <summary>Sin servicio de autorización real (modo simulado o sin URL): la denegación queda solo en el log técnico.</summary>
public sealed class RegistroDeAccesosDenegadosEnLog : IRegistroDeAccesosDenegados
{
    private readonly ILogger<RegistroDeAccesosDenegadosEnLog> _logger;

    public RegistroDeAccesosDenegadosEnLog(ILogger<RegistroDeAccesosDenegadosEnLog> logger) => _logger = logger;

    public Task InformarAsync(AccesoDenegadoInformado acceso, CancellationToken ct = default)
    {
        _logger.LogInformation("Acceso denegado a {Usuario} en {Operacion} ({Motivo}).", acceso.Usuario, acceso.Operacion, acceso.Motivo);
        return Task.CompletedTask;
    }
}
