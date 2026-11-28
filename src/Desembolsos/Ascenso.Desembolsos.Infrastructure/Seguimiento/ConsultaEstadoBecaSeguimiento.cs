using System.Net;
using System.Net.Http.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Infrastructure.Seguimiento;

/// <summary>
/// ACL hacia Seguimiento (Área 5). Falla cerrado: lo que no se entiende no se interpreta como permitido.
/// </summary>
public sealed class ConsultaEstadoBecaSeguimiento : IConsultaEstadoBeca
{
    private readonly HttpClient _http;

    public ConsultaEstadoBecaSeguimiento(HttpClient http) => _http = http;

    public async Task<InformacionDeBeca?> ObtenerAsync(BecaId becaId, CancellationToken ct)
    {
        using var respuesta = await _http.GetAsync(
            $"api/seguimiento/becas/{becaId.Valor}/estado-para-pagos", ct);

        if (respuesta.StatusCode == HttpStatusCode.NotFound)
            return null;

        respuesta.EnsureSuccessStatusCode();

        var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaDeEstado>(ct);

        if (cuerpo?.BecarioId is not { } becarioGuid || becarioGuid == Guid.Empty)
            throw new InvalidOperationException("Seguimiento no informó el becario de la beca.");

        // Solo por nombre: se rechazan valores numéricos como "1" y estados que este servicio no conoce.
        var nombre = Enum.GetNames<EstadoDeLaBeca>().FirstOrDefault(
            n => string.Equals(n, cuerpo.Estado?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (nombre is null)
            throw new InvalidOperationException("Seguimiento devolvió un estado de beca desconocido.");

        return new InformacionDeBeca(new BecarioId(becarioGuid), Enum.Parse<EstadoDeLaBeca>(nombre));
    }

    private sealed record RespuestaDeEstado(Guid? BecarioId, string? Estado);
}
