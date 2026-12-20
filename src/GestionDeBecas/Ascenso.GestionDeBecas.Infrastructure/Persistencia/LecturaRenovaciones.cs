using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

internal sealed class LecturaRenovaciones(GestionDeBecasDbContext db) : ILecturaRenovaciones
{
    public Task<Candidata[]> Pendientes(CancellationToken ct) =>
        (from r in db.Renovaciones join b in db.Becas on r.BecaId equals b.Id
         where r.Estado == "PendienteDeEvaluacion" orderby r.Periodo, r.Id
         select new Candidata(r.Id,b.Id,b.ProgramaId,b.PersonaId,b.UniversidadId)).ToArrayAsync(ct);

    public Task<Hito[]> Historial(Guid beca, CancellationToken ct) => db.Bitacora.Where(x => x.AgregadoId == beca)
        .OrderByDescending(x => x.OcurridoEn).Take(30).Select(x => new Hito(x.TipoDeEvento,x.OcurridoEn)).ToArrayAsync(ct);

    public async Task<Cifras> UltimasCifras(Guid programa, CancellationToken ct) =>
        await (from r in db.Renovaciones join b in db.Becas on r.BecaId equals b.Id
               where b.ProgramaId == programa && r.DisponibleConsultadoEn != null
               orderby r.DisponibleConsultadoEn descending
               select new Cifras(r.UltimoDisponibleInformado,r.DisponibleConsultadoEn)).FirstOrDefaultAsync(ct) ?? new(null,null);

    public async Task<EvaluacionAcademicaVigente?> Evaluar(Beca beca, ContextoDeRenovacion? respaldo, CancellationToken ct)
    {
        var seguimientos = db.Set<SeguimientoFila>().Where(x => x.BecaId == beca.Id.Valor);
        var pendiente = await db.Set<ConsecuenciaPropuesta>().AnyAsync(p => p.Estado == "Pendiente" &&
            seguimientos.Any(s => s.Id == p.SeguimientoId), ct);
        var actual = await seguimientos.AsNoTracking().SingleOrDefaultAsync(s => s.PeriodoAcademicoId == beca.PeriodoAcademicoId, ct);
        if (actual == null)
            return respaldo?.Evaluacion is { } e ? e with { HayConsecuenciaPendiente = pendiente || e.HayConsecuenciaPendiente } : null;
        var datos = await (from r in db.Set<ReporteFila>() join ev in db.Set<EvaluacionFila>() on r.Id equals ev.ReporteId
            where r.SeguimientoId == actual.Id && r.EsVigente && ev.SeguimientoId == actual.Id
            select new { r.Datos, r.Id, ev.Resultado, Evaluacion = ev.Id }).SingleOrDefaultAsync(ct);
        if (datos == null || JsonSerializer.Deserialize<ReporteAcademico>(datos.Datos)?.Datos.Promedio is not decimal promedio) return null;
        return new(beca.Id,beca.PeriodoAcademicoId,datos.Resultado == "Cumple",promedio,pendiente,datos.Id,datos.Evaluacion);
    }

    public Task Reintentar(Guid id, DateTimeOffset ahora, CancellationToken ct) =>
        db.Renovaciones.Where(r => r.Id == id && r.Estado == "PendienteDeEvaluacion" && r.Monto != null &&
            (r.OperacionDeLiberacionId == null || r.LiberadaEn != null) && (r.ResultadoDeReserva == "SinReserva" || r.ResultadoDeReserva == "ReservaSolicitada"))
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.ResultadoDeReserva,"ReservaSolicitada")
                .SetProperty(r => r.OperacionDeLiberacionId,(Guid?)null)
                .SetProperty(r => r.LiberadaEn,(DateTimeOffset?)null)
                .SetProperty(r => r.MontoLiberado,(decimal?)null)
                .SetProperty(r => r.ProximoIntentoEn,ahora), ct);
}
