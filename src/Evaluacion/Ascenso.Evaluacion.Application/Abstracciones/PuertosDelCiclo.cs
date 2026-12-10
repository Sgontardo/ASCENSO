using Ascenso.Evaluacion.Application.Rubricas;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Application.Abstracciones;

/// <summary>Repositorio del agregado CicloDeEvaluacion (mismo id que el ciclo de postulación).</summary>
public interface ICicloDeEvaluacionRepository
{
    Task<CicloDeEvaluacion?> Obtener(CicloId cicloId, CancellationToken ct = default);

    /// <summary>
    /// El ciclo leído con <c>SELECT … FOR SHARE</c> hasta el fin de la transacción: el periodo de revisión no puede
    /// cerrarse mientras un evaluador guarda, envía o declara (15, decisión 59 de 18). Varios evaluadores lo leen a la vez.
    /// </summary>
    Task<CicloDeEvaluacion?> ObtenerConPeriodoBloqueado(CicloId cicloId, CancellationToken ct = default);

    /// <summary>
    /// El ciclo leído con <c>SELECT … FOR UPDATE</c> hasta el fin de la transacción: serializa el cierre del periodo
    /// y la asignación de evaluadores con los comandos de los evaluadores (HU-19, RD-77).
    /// </summary>
    Task<CicloDeEvaluacion?> ObtenerParaModificar(CicloId cicloId, CancellationToken ct = default);

    /// <summary>
    /// Ciclos con el periodo Abierto, fecha límite vencida (&lt;= ahora) y sin alerta de vencimiento registrada,
    /// tomados para modificar (HU-19 FA-3, RF-26, RD-78).
    /// </summary>
    Task<IReadOnlyList<CicloDeEvaluacion>> ConRevisionVencidaSinAlerta(
        DateTimeOffset ahora, CancellationToken ct = default);

    /// <summary>Registra un ciclo nuevo; se guarda al confirmar la unidad de trabajo.</summary>
    void Agregar(CicloDeEvaluacion ciclo);
}

/// <summary>
/// Ciclo de postulación del Área 1 (HU-03) tal como lo necesita este contexto: existencia, programa, fecha de
/// apertura y periodo académico (aditivo, HU-20 para el otorgamiento). Lo traduce el adaptador del puerto
/// <see cref="ICatalogoDeCiclos"/>.
/// </summary>
public sealed record CicloDePostulacion(
    CicloId CicloId, ProgramaId ProgramaId, DateTimeOffset Apertura, Guid? PeriodoAcademicoId = null);

/// <summary>
/// Puerto de salida hacia el contexto de Postulaciones (Área 1), con capa anticorrupción (D-A2-08).
/// </summary>
public interface ICatalogoDeCiclos
{
    /// <summary>El ciclo de postulación, o null si no existe.</summary>
    Task<CicloDePostulacion?> Obtener(CicloId cicloId, CancellationToken ct = default);
}

/// <summary>Lado de lectura de la rúbrica (CQRS): proyecciones directas a DTOs.</summary>
public interface ILecturaDeRubricas
{
    /// <summary>La rúbrica del ciclo, o null si el ciclo todavía no tiene ciclo de evaluación.</summary>
    Task<RubricaDto?> ObtenerRubrica(CicloId cicloId, CancellationToken ct = default);

    /// <summary>
    /// Rúbrica Vigente o Congelada del ciclo del programa con la apertura más reciente anterior a la dada (RD-45),
    /// o null si no hay.
    /// </summary>
    Task<RubricaAnteriorDto?> ObtenerRubricaAnterior(
        ProgramaId programaId, DateTimeOffset aperturaDelCicloActual, CancellationToken ct = default);

    Task<bool> HayRubricaAnterior(
        ProgramaId programaId, DateTimeOffset aperturaDelCicloActual, CancellationToken ct = default);
}

public static class CatalogoDeCiclosExtensiones
{
    /// <summary>
    /// El ciclo de postulación solo si existe y pertenece al programa indicado; si no, <see cref="CicloErrors.NoEncontrado"/>
    /// sin distinguir los casos (HU-15 precondiciones, RD-46).
    /// </summary>
    public static async Task<Result<CicloDePostulacion>> ObtenerDelPrograma(
        this ICatalogoDeCiclos catalogo, Guid cicloId, Guid programaId, CancellationToken ct = default)
    {
        var ciclo = await catalogo.Obtener(new CicloId(cicloId), ct);
        return ciclo is not null && ciclo.ProgramaId == new ProgramaId(programaId)
            ? ciclo
            : CicloErrors.NoEncontrado;
    }
}
