using System.Globalization;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Infrastructure.Programas;

/// <summary>
/// Adaptador ACL hacia Programas y Fondos (Área 3):
/// <c>POST {AREA3_PROGRAMAS_URL}/programas/{programaId}/ciclos/{cicloId}/condiciones-de-otorgamiento</c>.
/// Devuelve cupo del ciclo, presupuesto disponible y monto estimado por postulación (HU-20, D-A2-08, decisión 11 de 18).
/// </summary>
internal sealed class CondicionesDelProgramaHttp : ICondicionesDelPrograma
{
    private readonly HttpClient _http;

    public CondicionesDelProgramaHttp(HttpClient http) => _http = http;

    public async Task<Result<CondicionesDelCicloExterno>> ObtenerDelCiclo(
        ProgramaId programaId,
        CicloId cicloId,
        IReadOnlyCollection<PostulacionId> postulaciones,
        CancellationToken ct = default)
    {
        try
        {
            var respuesta = await _http.PostAsJsonAsync(
                $"programas/{programaId.Valor}/ciclos/{cicloId.Valor}/condiciones-de-otorgamiento",
                new { postulacionIds = postulaciones.Select(p => p.Valor).ToList() },
                ct);

            if (!respuesta.IsSuccessStatusCode)
                return RankingErrors.CondicionesNoDisponibles($"Área 3 respondió HTTP {(int)respuesta.StatusCode}.");

            var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaArea3>(ct);
            if (cuerpo is null)
                return RankingErrors.CondicionesNoDisponibles("Respuesta vacía del Área 3.");

            var presupuesto = Dinero.Crear(cuerpo.PresupuestoDisponible);
            if (presupuesto.EsFallo)
                return RankingErrors.CondicionesNoDisponibles(presupuesto.Error.Descripcion);

            var montos = new Dictionary<PostulacionId, Dinero>();
            foreach (var item in cuerpo.MontosEstimados ?? Array.Empty<MontoPorPostulacionArea3>())
            {
                var dinero = Dinero.Crear(item.MontoEstimado);
                if (dinero.EsFallo)
                    return RankingErrors.CondicionesNoDisponibles(dinero.Error.Descripcion);
                montos[new PostulacionId(item.PostulacionId)] = dinero.Valor;
            }

            return new CondicionesDelCicloExterno(cuerpo.CupoDelCiclo, presupuesto.Valor, montos);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return RankingErrors.CondicionesNoDisponibles(ex.Message);
        }
    }

    private sealed record MontoPorPostulacionArea3(Guid PostulacionId, decimal MontoEstimado);
    private sealed record RespuestaArea3(
        int CupoDelCiclo,
        decimal PresupuestoDisponible,
        IReadOnlyList<MontoPorPostulacionArea3>? MontosEstimados);
}

/// <summary>
/// Condiciones de otorgamiento simuladas para desarrollo local y pruebas (D-A2-08).
/// Solo permitido en Development (validado en Program.cs).
/// </summary>
internal sealed class CondicionesDelProgramaSimulado : ICondicionesDelPrograma
{
    public const string ClaveUsar = "CondicionesDelPrograma:UsarSimulado";
    public const string SeccionCiclos = "CondicionesDelProgramaSimulado:Ciclos";

    private readonly IReadOnlyDictionary<CicloId, (int Cupo, Dinero Presupuesto, Dinero MontoPorDefecto)> _porCiclo;

    public CondicionesDelProgramaSimulado(
        IReadOnlyDictionary<CicloId, (int Cupo, Dinero Presupuesto, Dinero MontoPorDefecto)> porCiclo) =>
        _porCiclo = porCiclo;

    public static CondicionesDelProgramaSimulado Desde(IConfiguration configuracion)
    {
        var mapa = new Dictionary<CicloId, (int, Dinero, Dinero)>();
        foreach (var item in configuracion.GetSection(SeccionCiclos).GetChildren())
        {
            var cicloId = new CicloId(Guid.Parse(item["CicloId"]!));
            var cupo = int.Parse(item["CupoDelCiclo"]!, CultureInfo.InvariantCulture);
            var presupuesto = Dinero.Crear(decimal.Parse(item["PresupuestoDisponible"]!, CultureInfo.InvariantCulture)).Valor;
            var monto = Dinero.Crear(decimal.Parse(item["MontoEstimadoPorDefecto"]!, CultureInfo.InvariantCulture)).Valor;
            mapa[cicloId] = (cupo, presupuesto, monto);
        }
        return new CondicionesDelProgramaSimulado(mapa);
    }

    public Task<Result<CondicionesDelCicloExterno>> ObtenerDelCiclo(
        ProgramaId programaId,
        CicloId cicloId,
        IReadOnlyCollection<PostulacionId> postulaciones,
        CancellationToken ct = default)
    {
        if (!_porCiclo.TryGetValue(cicloId, out var conf))
            return Task.FromResult(Result.Fallo<CondicionesDelCicloExterno>(
                RankingErrors.CondicionesNoDisponibles($"No hay condiciones simuladas configuradas para el ciclo {cicloId}.")));

        var montos = postulaciones.ToDictionary(p => p, _ => conf.MontoPorDefecto);
        return Task.FromResult(Result.Exito(new CondicionesDelCicloExterno(conf.Cupo, conf.Presupuesto, montos)));
    }
}
