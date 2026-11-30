using Ascenso.Programas.Application.Historial;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Persistence.Repositories;

/// <summary>HU-39: modelo de lectura <c>historial_de_becas</c> (postulaciones, becas, desembolsos y reportes).</summary>
public sealed class HistorialDeBecasRepository : IHistorialDeBecas
{
    private readonly BecasDbContext _db;

    public HistorialDeBecasRepository(BecasDbContext db) => _db = db;

    public async Task ProyectarPostulacionAsync(PostulacionHistorica p, CancellationToken ct = default)
    {
        var fila = _db.HistorialPostulaciones.Local.FirstOrDefault(f => f.PostulacionId == p.PostulacionId)
                   ?? await _db.HistorialPostulaciones.FirstOrDefaultAsync(f => f.PostulacionId == p.PostulacionId, ct);
        if (fila is null)
        {
            fila = new HistorialPostulacionFila { PostulacionId = p.PostulacionId, RecibidaEn = p.RecibidaEn };
            await _db.HistorialPostulaciones.AddAsync(fila, ct);
        }

        fila.PostulanteId = p.PostulanteId == Guid.Empty ? fila.PostulanteId : p.PostulanteId;
        fila.Identificacion = string.IsNullOrWhiteSpace(p.Identificacion) ? fila.Identificacion : p.Identificacion;
        fila.ProgramaId = p.ProgramaId == Guid.Empty ? fila.ProgramaId : p.ProgramaId;
        fila.CicloId = p.CicloId == Guid.Empty ? fila.CicloId : p.CicloId;
        fila.PeriodoAcademicoId = p.PeriodoAcademicoId ?? fila.PeriodoAcademicoId;
        fila.Estado = p.Estado;
        fila.Motivo = p.Motivo;
        fila.ActualizadaEn = p.RecibidaEn;
    }

    public async Task ProyectarBecaAsync(BecaHistorica b, CancellationToken ct = default)
    {
        var fila = _db.HistorialBecas.Local.FirstOrDefault(f => f.BecaId == b.BecaId)
                   ?? await _db.HistorialBecas.FirstOrDefaultAsync(f => f.BecaId == b.BecaId, ct);
        if (fila is null)
        {
            fila = new HistorialBecaFila { BecaId = b.BecaId, OtorgadaEn = b.OtorgadaEn };
            await _db.HistorialBecas.AddAsync(fila, ct);
        }

        fila.PostulanteId = b.PostulanteId;
        fila.Identificacion = b.Identificacion;
        fila.ProgramaId = b.ProgramaId;
        fila.PeriodoAcademicoId = b.PeriodoAcademicoId;
        fila.Cobertura = b.Cobertura;
        fila.EsCompleta = b.EsCompleta;
        fila.Estado = b.Estado;
        fila.MontoPorPeriodo = b.MontoPorPeriodo;
        fila.Motivo = b.Motivo;
        fila.ActualizadaEn = b.OtorgadaEn;
    }

    public async Task<HistorialEncontrado> BuscarAsync(string? identificacion, Guid? programaId, Guid? periodoAcademicoId, CancellationToken ct = default)
    {
        var postulaciones = await _db.HistorialPostulaciones.AsNoTracking()
            .Where(p => (identificacion == null || p.Identificacion == identificacion)
                        && (programaId == null || p.ProgramaId == programaId)
                        && (periodoAcademicoId == null || p.PeriodoAcademicoId == periodoAcademicoId))
            .ToListAsync(ct);
        var becas = await _db.HistorialBecas.AsNoTracking()
            .Where(b => (identificacion == null || b.Identificacion == identificacion)
                        && (programaId == null || b.ProgramaId == programaId)
                        && (periodoAcademicoId == null || b.PeriodoAcademicoId == periodoAcademicoId))
            .ToListAsync(ct);

        var ids = becas.Select(b => b.BecaId).ToList();
        var desembolsado = await _db.HistorialDesembolsos.AsNoTracking()
            .Where(d => d.BecaId.HasValue && ids.Contains(d.BecaId.Value))
            .GroupBy(d => d.BecaId!.Value)
            .Select(g => new { BecaId = g.Key, Total = g.Sum(d => d.Monto > d.MontoDevuelto ? d.Monto - d.MontoDevuelto : 0m) })
            .ToDictionaryAsync(d => d.BecaId, d => d.Total, ct);
        var reportes = (await _db.HistorialReportes.AsNoTracking().Where(r => ids.Contains(r.BecaId)).ToListAsync(ct))
            .GroupBy(r => r.BecaId).ToDictionary(g => g.Key, g => g.OrderBy(r => r.RegistradoEn)
                .Select(r => new CumplimientoPorPeriodo(r.PeriodoAcademicoId, r.Resultado, r.RegistradoEn)).ToList());

        return new HistorialEncontrado(
            postulaciones.Select(p => new PostulacionHistorica(p.PostulacionId, p.PostulanteId, p.Identificacion, p.ProgramaId, p.CicloId,
                p.PeriodoAcademicoId, p.Estado, p.Motivo, p.RecibidaEn)).ToList(),
            becas.Select(b => new BecaHistorica(b.BecaId, b.PostulanteId, b.Identificacion, b.ProgramaId, b.PeriodoAcademicoId, b.Cobertura,
                b.EsCompleta, b.Estado, b.MontoPorPeriodo, desembolsado.GetValueOrDefault(b.BecaId), b.Motivo, b.OtorgadaEn,
                reportes.GetValueOrDefault(b.BecaId) ?? [])).ToList());
    }
}
