using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Rankings;

/// <summary>
/// Servicio de dominio puro: calcula el puntaje consolidado (promedio simple de Enviadas, excluyendo Anuladas,
/// RD-07), detecta discrepancias contra el umbral de la rúbrica y ordena de mayor a menor con desempate estable
/// por fecha de recepción (HU-20 pasos 2 a 4, CA-20.1, CA-20.2, RD-81, RD-83).
/// </summary>
public sealed class ServicioDeConsolidacion
{
    public Result<IReadOnlyList<ResultadoDeConsolidacion>> Consolidar(
        IReadOnlyList<PostulacionAConsolidar> postulaciones,
        Rubrica rubrica,
        IReadOnlyDictionary<PostulacionId, Discrepancia>? discrepanciasResueltasPrevias = null)
    {
        var resultados = new List<ResultadoDeConsolidacion>(postulaciones.Count);

        foreach (var p in postulaciones)
        {
            if (p.PuntajesEnviados.Count == 0)
                return RankingErrors.SinEvaluacionesEnviadas(p.NombreDelPostulante);

            var consolidado = Puntaje.Promedio(p.PuntajesEnviados);
            var diferencia = Discrepancia.Entre(p.PuntajesEnviados);

            Discrepancia? discrepancia = null;
            if (diferencia is { } diff && rubrica.Umbral is { } umbral && umbral.EsSuperadoPor(diff))
            {
                if (discrepanciasResueltasPrevias is not null
                    && discrepanciasResueltasPrevias.TryGetValue(p.PostulacionId, out var previa)
                    && previa.Resuelta)
                {
                    discrepancia = new Discrepancia(diff, previa.Resuelta, previa.FormaDeResolucion, previa.Justificacion);
                }
                else
                {
                    discrepancia = new Discrepancia(diff, resuelta: false);
                }
            }

            resultados.Add(new ResultadoDeConsolidacion(
                p.PostulacionId,
                p.PostulanteId,
                p.NombreDelPostulante,
                p.RecibidaEn,
                consolidado,
                p.MontoEstimado,
                discrepancia,
                p.PuntajesEnviados.Select(x => x.Valor).ToList()));
        }

        // Orden determinístico: mayor puntaje primero, luego fecha de recepción ascendente y PostulacionId (RD-83).
        var ordenados = resultados
            .OrderByDescending(r => r.PuntajeConsolidado.Valor)
            .ThenBy(r => r.RecibidaEn)
            .ThenBy(r => r.PostulacionId.Valor)
            .ToList();

        return Result.Exito<IReadOnlyList<ResultadoDeConsolidacion>>(ordenados);
    }
}
