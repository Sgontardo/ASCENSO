using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Comites;
using Ascenso.Evaluacion.Application.Evaluaciones;
using Ascenso.Evaluacion.Application.Rubricas;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Evaluacion.Infrastructure.Persistencia;

/// <summary>Lado de lectura (CQRS): proyecciones sin seguimiento de cambios, directo a DTOs.</summary>
internal sealed class LecturaDelComite : ILecturaDelComite
{
    private readonly EvaluacionDbContext _db;

    public LecturaDelComite(EvaluacionDbContext db) => _db = db;

    public async Task<ComiteDto?> ObtenerComite(ProgramaId programaId, CancellationToken ct = default)
    {
        var fila = await _db.Comites.AsNoTracking()
            .Where(c => c.ProgramaId == programaId)
            .Select(c => new
            {
                c.JefaturaId,
                Miembros = c.Miembros.Select(m => new { m.UsuarioId, m.Nombre, m.Tipo, m.EstaActivo }).ToList()
            })
            .SingleOrDefaultAsync(ct);

        if (fila is null)
            return null;

        var miembros = fila.Miembros
            .OrderByDescending(m => m.EstaActivo)
            .ThenBy(m => m.Nombre)
            .Select(m => new MiembroDto(m.UsuarioId.Valor, m.Nombre, m.Tipo.ToString(), m.EstaActivo,
                fila.JefaturaId == m.UsuarioId))
            .ToList();

        var activos = miembros.Count(m => m.Activo);
        return new ComiteDto(programaId.Valor, fila.JefaturaId?.Valor,
            activos >= Domain.Comites.ComiteEvaluador.MinimoDeMiembrosActivos, miembros);
    }
}

internal sealed class LecturaDeEvaluaciones : ILecturaDeEvaluaciones
{
    private readonly EvaluacionDbContext _db;

    public LecturaDeEvaluaciones(EvaluacionDbContext db) => _db = db;

    /// <summary>
    /// Evaluaciones Anuladas del programa cuya postulación todavía está por debajo de su mínimo de válidas: dos, o
    /// una con excepción de evaluador único. Al reasignar, dejan de aparecer (RD-54).
    /// </summary>
    public async Task<IReadOnlyList<EvaluacionPorReasignarDto>> QueRequierenReasignacion(
        ProgramaId programaId, CancellationToken ct = default)
    {
        var anuladas = await _db.Evaluaciones.AsNoTracking()
            .Where(e => e.ProgramaId == programaId && e.Estado == EstadoEvaluacion.Anulada)
            .OrderByDescending(e => e.AnuladaEn)
            .Select(e => new { e.Id, e.CicloId, e.PostulacionId, e.EvaluadorId, e.MotivoDeAnulacion, e.AnuladaEn })
            .ToListAsync(ct);
        if (anuladas.Count == 0)
            return Array.Empty<EvaluacionPorReasignarDto>();

        var postulaciones = anuladas.Select(e => e.PostulacionId).Distinct().ToList();
        var validas = await _db.Evaluaciones.AsNoTracking()
            .Where(e => postulaciones.Contains(e.PostulacionId) && e.Estado != EstadoEvaluacion.Anulada)
            .GroupBy(e => e.PostulacionId)
            .Select(g => new { PostulacionId = g.Key, Cantidad = g.Count() })
            .ToDictionaryAsync(g => g.PostulacionId, g => g.Cantidad, ct);

        var ciclos = anuladas.Select(e => e.CicloId).Distinct().ToList();
        var conExcepcion = (await _db.Ciclos.AsNoTracking()
                .Where(c => ciclos.Contains(c.Id))
                .SelectMany(c => c.Excepciones.Select(x => x.PostulacionId))
                .ToListAsync(ct))
            .ToHashSet();

        return anuladas
            .Where(e => new SituacionDeLaPostulacion(
                validas.GetValueOrDefault(e.PostulacionId),
                Anuladas: 1,
                conExcepcion.Contains(e.PostulacionId)
                    ? CicloDeEvaluacion.MinimoConExcepcion
                    : CicloDeEvaluacion.MinimoDeEvaluaciones).RequiereReasignacion)
            .Select(e => new EvaluacionPorReasignarDto(
                e.Id.Valor, e.PostulacionId.Valor, e.EvaluadorId.Valor,
                e.MotivoDeAnulacion?.ToString() ?? string.Empty, e.AnuladaEn ?? default))
            .ToList();
    }
}

/// <summary>Lectura de la asignación de evaluadores (HU-16): estado del ciclo y conteos por postulación.</summary>
internal sealed class LecturaDeAsignaciones : ILecturaDeAsignaciones
{
    private readonly EvaluacionDbContext _db;

    public LecturaDeAsignaciones(EvaluacionDbContext db) => _db = db;

    public async Task<CicloEnAsignacion?> ObtenerCiclo(CicloId cicloId, CancellationToken ct = default)
    {
        var ciclo = await _db.Ciclos.AsNoTracking().SingleOrDefaultAsync(c => c.Id == cicloId, ct);
        return ciclo is null
            ? null
            : new CicloEnAsignacion(
                ciclo.Rubrica.Estado.ToString(),
                ciclo.Periodo.Estado.ToString(),
                ciclo.Periodo.FechaLimite?.Valor,
                ciclo.Excepciones.Select(e => e.PostulacionId).ToHashSet());
    }

    public async Task<IReadOnlyDictionary<PostulacionId, ConteoDeEvaluaciones>> ContarPorPostulacion(
        CicloId cicloId, CancellationToken ct = default) =>
        await _db.Evaluaciones.AsNoTracking()
            .Where(e => e.CicloId == cicloId)
            .GroupBy(e => e.PostulacionId)
            .Select(g => new
            {
                PostulacionId = g.Key,
                Validas = g.Count(e => e.Estado != EstadoEvaluacion.Anulada),
                Anuladas = g.Count(e => e.Estado == EstadoEvaluacion.Anulada)
            })
            .ToDictionaryAsync(g => g.PostulacionId, g => new ConteoDeEvaluaciones(g.Validas, g.Anuladas), ct);
}

/// <summary>Lectura de las rúbricas (HU-15): la del ciclo y la del ciclo anterior para copiar (RD-45).</summary>
internal sealed class LecturaDeRubricas : ILecturaDeRubricas
{
    private readonly EvaluacionDbContext _db;

    public LecturaDeRubricas(EvaluacionDbContext db) => _db = db;

    public async Task<RubricaDto?> ObtenerRubrica(CicloId cicloId, CancellationToken ct = default)
    {
        var ciclo = await _db.Ciclos.AsNoTracking().SingleOrDefaultAsync(c => c.Id == cicloId, ct);
        return ciclo is null ? null : RubricaDto.Desde(ciclo, hayRubricaAnterior: false);
    }

    public async Task<RubricaAnteriorDto?> ObtenerRubricaAnterior(
        ProgramaId programaId, DateTimeOffset aperturaDelCicloActual, CancellationToken ct = default)
    {
        var anterior = await Anteriores(programaId, aperturaDelCicloActual)
            .OrderByDescending(c => c.AperturaDelCiclo)
            .FirstOrDefaultAsync(ct);
        if (anterior is null)
            return null;

        var rubrica = RubricaDto.Desde(anterior, hayRubricaAnterior: false);
        return new RubricaAnteriorDto(rubrica.CicloId, rubrica.Estado, rubrica.Criterios,
            rubrica.UmbralDeDiscrepancia ?? 0m, rubrica.PuntajeMinimoDeAprobacion);
    }

    public Task<bool> HayRubricaAnterior(
        ProgramaId programaId, DateTimeOffset aperturaDelCicloActual, CancellationToken ct = default) =>
        Anteriores(programaId, aperturaDelCicloActual).AnyAsync(ct);

    /// <summary>Ciclos del programa abiertos antes que el actual, con una rúbrica Vigente o Congelada.</summary>
    private IQueryable<CicloDeEvaluacion> Anteriores(ProgramaId programaId, DateTimeOffset aperturaDelCicloActual) =>
        _db.Ciclos.AsNoTracking().Where(c =>
            c.ProgramaId == programaId
            && c.AperturaDelCiclo < aperturaDelCicloActual
            && c.Rubrica.Estado != EstadoRubrica.Borrador);
}
