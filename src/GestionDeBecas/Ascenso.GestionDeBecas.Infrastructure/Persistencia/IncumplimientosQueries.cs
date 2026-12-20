using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using C = Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia;
using System.Text.Json;
namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

internal class IncumplimientosQueries(GestionDeBecasDbContext db) : IIncumplimientos
{
    public Task<ReferenciaPropuesta[]> Pendientes(CancellationToken ct) => Consecuencias.Referencias(db, null).ToArrayAsync(ct);

    public async Task<DetalleIncumplimiento?> Detalle(ReferenciaPropuesta fila, CancellationToken ct)
    {
        var p = fila.Propuesta;
        var periodo = await (from s in db.Set<SeguimientoFila>()
                             join propuesta in db.Set<ConsecuenciaPropuesta>() on s.Id equals propuesta.SeguimientoId
                             where propuesta.Id == p.Id && propuesta.Estado == "Pendiente" && s.BecaId == fila.BecaId
                             select s.Periodo).SingleOrDefaultAsync(ct);
        if (periodo == null) return null;
        var evaluacion = p.Origen == "Evaluacion" ? await db.Set<EvaluacionFila>().AsNoTracking()
            .SingleAsync(e => e.Id == p.OrigenId && e.SeguimientoId == p.SeguimientoId, ct) : null;
        var reportes = db.Set<ReporteFila>().Where(r => r.SeguimientoId == p.SeguimientoId);
        var datos = await (evaluacion == null ? reportes.Where(r => r.EsVigente) : reportes.Where(r => r.Id == evaluacion.ReporteId))
            .Select(r => r.Datos).SingleOrDefaultAsync(ct);
        var seguimientos = db.Set<SeguimientoFila>().Where(s => s.BecaId == fila.BecaId).Select(s => s.Id);
        var historial = await db.Bitacora.Where(b =>
            (b.AgregadoId == fila.BecaId && b.TipoDeEvento == "BecaSuspendida") ||
            (seguimientos.Contains(b.AgregadoId) && b.TipoDeEvento == "LlamadoDeAtencionRegistrado"))
            .OrderByDescending(b => b.OcurridoEn).Select(b => new { b.TipoDeEvento, b.OcurridoEn, b.Datos, b.Justificacion }).ToArrayAsync(ct);
        return new(periodo, evaluacion?.Restaurar().Incumplidas ?? [new("Reporte académico", "Entregado", "No entregado")],
            datos == null ? null : JsonSerializer.Deserialize<ReporteAcademico>(datos),
            historial.Select(b => new Antecedente(b.TipoDeEvento, b.OcurridoEn,
                JsonSerializer.Deserialize<JsonElement>(b.Datos).TryGetProperty("motivo", out var motivo) ? motivo.GetString() : b.Justificacion)).ToArray());
    }
}
