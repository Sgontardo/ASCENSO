using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Comites;
using Ascenso.Evaluacion.Application.Evaluaciones;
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

    public async Task<IReadOnlyList<EvaluacionPorReasignarDto>> QueRequierenReasignacion(
        ProgramaId programaId, CancellationToken ct = default)
    {
        var filas = await _db.Evaluaciones.AsNoTracking()
            .Where(e => e.ProgramaId == programaId && e.Estado == EstadoEvaluacion.Anulada)
            .OrderByDescending(e => e.AnuladaEn)
            .Select(e => new { e.Id, e.PostulacionId, e.EvaluadorId, e.MotivoDeAnulacion, e.AnuladaEn })
            .ToListAsync(ct);

        return filas.Select(e => new EvaluacionPorReasignarDto(
                e.Id.Valor, e.PostulacionId.Valor, e.EvaluadorId.Valor,
                e.MotivoDeAnulacion?.ToString() ?? string.Empty, e.AnuladaEn ?? default))
            .ToList();
    }
}
