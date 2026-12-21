using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Otorgamiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using Microsoft.Extensions.Configuration;

namespace Ascenso.GestionDeBecas.Infrastructure.Calendario;

/// <summary>
/// Adaptador HTTP hacia Calendario Académico (Área 7 · Administración):
/// <c>GET {AREA7_CALENDARIO_URL}/api/calendario/periodos/{periodoAcademicoId}</c>.
/// Ante indisponibilidad o 404 devuelve un fallo transitorio para que el outbox emisor reintente (D1).
/// </summary>
public sealed class ConsultaDePeriodosHttp(IHttpClientFactory httpClientFactory, IConfiguration configuracion)
    : Application.Conclusion.IFinDePeriodo, IConsultaDePeriodos, Application.CicloDeVida.IPeriodoDeReactivacion
{
    public const string NombreHttpClient = "CalendarioAcademico";
    public const string ClaveUrl = "AREA7_CALENDARIO_URL";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<PeriodoAcademico>> ObtenerPorIdAsync(Guid periodoAcademicoId, CancellationToken ct = default)
    {
        if (periodoAcademicoId == Guid.Empty)
            return Error.Validacion("El periodoAcademicoId es obligatorio.");

        var baseTexto = configuracion[ClaveUrl]?.Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseTexto))
            return OtorgamientoErrors.CalendarioNoDisponible($"Falta configurar la variable {ClaveUrl}.");

        var prefijo = baseTexto.EndsWith("/api/calendario", StringComparison.OrdinalIgnoreCase)
            ? baseTexto
            : $"{baseTexto}/api/calendario";

        var url = $"{prefijo}/periodos/{periodoAcademicoId}";

        try
        {
            var cliente = httpClientFactory.CreateClient(NombreHttpClient);
            using var respuesta = await cliente.GetAsync(url, ct);

            if (respuesta.StatusCode == HttpStatusCode.NotFound)
                return OtorgamientoErrors.PeriodoAunNoDisponible(periodoAcademicoId);

            if (!respuesta.IsSuccessStatusCode)
            {
                return OtorgamientoErrors.CalendarioNoDisponible(
                    $"El servicio devolvió HTTP {(int)respuesta.StatusCode}.");
            }

            var dto = await respuesta.Content.ReadFromJsonAsync<RespuestaPeriodoCalendario>(Json, ct);
            if (dto is null || string.IsNullOrWhiteSpace(dto.Codigo))
                return OtorgamientoErrors.CalendarioNoDisponible("La respuesta de Calendario no incluyó el código del periodo.");

            return PeriodoAcademico.Crear(dto.Codigo);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
            || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            return OtorgamientoErrors.CalendarioNoDisponible(ex.Message);
        }
    }

    public async Task<Result<Application.CicloDeVida.PeriodoVigente>> ActualAsync(CancellationToken ct)
    {
        var url = configuracion[ClaveUrl]?.Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(url)) return OtorgamientoErrors.CalendarioNoDisponible("Falta el calendario.");
        if (!url.EndsWith("/api/calendario", StringComparison.OrdinalIgnoreCase)) url += "/api/calendario";
        try
        {
            var dto = await httpClientFactory.CreateClient(NombreHttpClient)
                .GetFromJsonAsync<RespuestaPeriodoCalendario>($"{url}/periodo-actual", Json, ct);
            if (dto?.Id is not Guid id || id == Guid.Empty || string.IsNullOrWhiteSpace(dto.Codigo))
                return OtorgamientoErrors.CalendarioNoDisponible("Periodo vigente incompleto.");
            var codigo = PeriodoAcademico.Crear(dto.Codigo);
            if (codigo.EsFallo) return codigo.Error;
            return new Application.CicloDeVida.PeriodoVigente(id, codigo.Valor);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException ||
            ex is TaskCanceledException && !ct.IsCancellationRequested)
        {
            return OtorgamientoErrors.CalendarioNoDisponible(ex.Message);
        }
    }

    public async Task<DateOnly?> Obtener(Guid periodoId, CancellationToken ct)
    {
        var url = configuracion[ClaveUrl]?.Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (!url.EndsWith("/api/calendario", StringComparison.OrdinalIgnoreCase)) url += "/api/calendario";
        try
        {
            var dto = await httpClientFactory.CreateClient(NombreHttpClient)
                .GetFromJsonAsync<RespuestaPeriodoCalendario>($"{url}/periodos/{periodoId}", Json, ct);
            return dto?.Id == periodoId && dto.FechaFin > DateOnly.MinValue ? dto.FechaFin : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException ||
            ex is TaskCanceledException && !ct.IsCancellationRequested) { return null; }
    }

    private sealed record RespuestaPeriodoCalendario(Guid? Id, string? Codigo, DateOnly? FechaFin = null);
}
