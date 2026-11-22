using System.Collections.Concurrent;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;

namespace Ascenso.Evaluacion.Integration.Tests.Apoyo;

/// <summary>Condiciones de otorgamiento del Área 3 en memoria para pruebas de integración y API (HU-20).</summary>
public sealed class CondicionesEnMemoria : ICondicionesDelPrograma
{
    private readonly ConcurrentDictionary<CicloId, (int Cupo, Dinero Presupuesto, Dinero MontoPorDefecto, Dictionary<PostulacionId, Dinero> Montos)> _porCiclo = new();

    public void Registrar(
        CicloId ciclo,
        int cupo,
        decimal presupuesto,
        decimal montoPorDefecto = 1000m,
        Dictionary<PostulacionId, decimal>? montosPorPostulacion = null)
    {
        var montos = (montosPorPostulacion ?? new Dictionary<PostulacionId, decimal>())
            .ToDictionary(kv => kv.Key, kv => Dinero.Crear(kv.Value).Valor);
        _porCiclo[ciclo] = (cupo, Dinero.Crear(presupuesto).Valor, Dinero.Crear(montoPorDefecto).Valor, montos);
    }

    public Task<Result<CondicionesDelCicloExterno>> ObtenerDelCiclo(
        ProgramaId programaId,
        CicloId cicloId,
        IReadOnlyCollection<PostulacionId> postulaciones,
        CancellationToken ct = default)
    {
        if (!_porCiclo.TryGetValue(cicloId, out var conf))
            return Task.FromResult(Result.Fallo<CondicionesDelCicloExterno>(
                RankingErrors.CondicionesNoDisponibles($"Sin condiciones para el ciclo {cicloId}.")));

        var montos = postulaciones.ToDictionary(
            p => p,
            p => conf.Montos.TryGetValue(p, out var m) ? m : conf.MontoPorDefecto);

        return Task.FromResult(Result.Exito(new CondicionesDelCicloExterno(conf.Cupo, conf.Presupuesto, montos)));
    }
}
