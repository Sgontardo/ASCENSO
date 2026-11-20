using System.Collections.Concurrent;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Integration.Tests.Apoyo;

/// <summary>
/// Postulaciones En evaluación del Área 1 para las pruebas (HU-16): cada prueba registra las de sus propios ciclos.
/// </summary>
public sealed class PostulacionesEnMemoria : ICatalogoDePostulaciones
{
    private readonly ConcurrentDictionary<CicloId, ConcurrentBag<PostulacionEnEvaluacion>> _porCiclo = new();

    /// <summary>Registra una postulación En evaluación del ciclo, con un postulante propio salvo que se indique.</summary>
    public PostulacionEnEvaluacion Registrar(
        CicloId ciclo, ProgramaId programa, PostulanteId? postulante = null, string nombre = "Postulante de prueba",
        string universidad = "UCAB", string carrera = "Ingeniería Informática")
    {
        var postulacion = new PostulacionEnEvaluacion(
            PostulacionId.Nuevo(), postulante ?? PostulanteId.Nuevo(), ciclo, programa, nombre,
            new DateTimeOffset(2026, 11, 12, 9, 0, 0, TimeSpan.Zero).AddMinutes(_porCiclo.GetValueOrDefault(ciclo)?.Count ?? 0),
            universidad, carrera);
        _porCiclo.GetOrAdd(ciclo, _ => new ConcurrentBag<PostulacionEnEvaluacion>()).Add(postulacion);
        return postulacion;
    }

    public Task<IReadOnlyList<PostulacionEnEvaluacion>> ObtenerEnEvaluacion(CicloId cicloId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PostulacionEnEvaluacion>>(
            _porCiclo.TryGetValue(cicloId, out var postulaciones)
                ? postulaciones.OrderBy(p => p.RecibidaEn).ToList()
                : Array.Empty<PostulacionEnEvaluacion>());
}
