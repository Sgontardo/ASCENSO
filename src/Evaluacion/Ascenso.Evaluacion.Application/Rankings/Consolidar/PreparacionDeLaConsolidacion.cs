using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Rankings;

namespace Ascenso.Evaluacion.Application.Rankings.Consolidar;

/// <summary>
/// Datos externos de una consolidación: el ciclo del programa, sus postulaciones En evaluación y las condiciones
/// del Área 3. Se obtienen antes de tomar el bloqueo del ciclo (RD-86).
/// </summary>
public sealed record DatosParaConsolidar(
    CicloDePostulacion Ciclo,
    IReadOnlyList<PostulacionEnEvaluacion> Postulaciones,
    CondicionesDelCicloExterno Condiciones);

/// <summary>
/// Preparación reutilizable de la consolidación (HU-20 RD-86, HU-22 decisión 5): la consulta de Áreas 1 y 3 y la
/// composición de las entradas con los puntajes Enviados. La comparten <c>ConsolidarEvaluaciones</c> y la rama
/// adicional de <c>EnviarEvaluacion</c> para no divergir ni anidar comandos.
/// </summary>
public sealed class PreparacionDeLaConsolidacion
{
    private readonly ICatalogoDeCiclos _catalogoDeCiclos;
    private readonly ICatalogoDePostulaciones _postulaciones;
    private readonly ICondicionesDelPrograma _condicionesDelPrograma;

    public PreparacionDeLaConsolidacion(
        ICatalogoDeCiclos catalogoDeCiclos,
        ICatalogoDePostulaciones postulaciones,
        ICondicionesDelPrograma condicionesDelPrograma)
    {
        _catalogoDeCiclos = catalogoDeCiclos;
        _postulaciones = postulaciones;
        _condicionesDelPrograma = condicionesDelPrograma;
    }

    /// <summary>Valida el ciclo del programa y consulta las postulaciones En evaluación y las condiciones (Áreas 1 y 3).</summary>
    public async Task<Result<DatosParaConsolidar>> PrepararDatos(
        Guid programaId, Guid cicloId, CancellationToken ct)
    {
        var cicloDePostulacion = await _catalogoDeCiclos.ObtenerDelPrograma(cicloId, programaId, ct); // RD-46
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;

        var idCiclo = cicloDePostulacion.Valor.CicloId;
        var enEvaluacion = (await _postulaciones.ObtenerEnEvaluacion(idCiclo, ct))
            .Where(p => p.CicloId == idCiclo)
            .ToList();

        var condiciones = await _condicionesDelPrograma.ObtenerDelCiclo(
            new ProgramaId(programaId), idCiclo, enEvaluacion.Select(p => p.PostulacionId).ToList(), ct);
        if (condiciones.EsFallo)
            return condiciones.Error;

        return new DatosParaConsolidar(cicloDePostulacion.Valor, enEvaluacion, condiciones.Valor);
    }

    /// <summary>
    /// Compone las entradas de la consolidación con los puntajes Enviados, aplicando la misma validación de montos
    /// de HU-20. El orden y los totales no cambian respecto de la consolidación manual.
    /// </summary>
    public Result<IReadOnlyList<PostulacionAConsolidar>> ComponerEntradas(
        DatosParaConsolidar datos, IReadOnlyList<EvaluacionEnRevision> evaluaciones)
    {
        var porPostulacion = evaluaciones
            .Where(e => e.Estado == EstadoEvaluacion.Enviada && e.Puntaje is not null)
            .ToLookup(e => e.PostulacionId);

        var entradas = new List<PostulacionAConsolidar>(datos.Postulaciones.Count);
        foreach (var p in datos.Postulaciones)
        {
            if (!datos.Condiciones.MontosEstimados.TryGetValue(p.PostulacionId, out var monto))
                return RankingErrors.CondicionesNoDisponibles(
                    $"Falta el monto estimado para la postulación {p.PostulacionId}.");

            var puntajes = porPostulacion[p.PostulacionId]
                .Select(e => Puntaje.Crear(e.Puntaje!.Value).Valor)
                .ToList();

            entradas.Add(new PostulacionAConsolidar(
                p.PostulacionId, p.PostulanteId, p.NombreDelPostulante, p.RecibidaEn, monto, puntajes,
                p.Identificacion, p.UniversidadId, p.CarreraId));
        }

        return Result.Exito<IReadOnlyList<PostulacionAConsolidar>>(entradas);
    }

    /// <summary>Cupo y presupuesto del ciclo para la política de línea de corte.</summary>
    public static CondicionesDeOtorgamiento Condiciones(DatosParaConsolidar datos) =>
        new(datos.Condiciones.CupoDelCiclo, datos.Condiciones.PresupuestoDisponible);
}
