using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Revisiones;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

public sealed class RevisionesDeSuspensionRepository(DesembolsosDbContext db, RegistroDeAgregados registro)
    : IRevisionDeSuspensionRepository, IRevisionesDeSuspensionQueries, IAlertasDeRevisionRepository
{
    public Task<bool> BecaFinalizadaAsync(Guid becaId, CancellationToken ct) =>
        db.BecasParaPagos.AnyAsync(b => b.BecaId == becaId &&
            (b.Estado == "Revocada" || b.Estado == "Concluida"), ct);

    public Task BloquearBecaAsync(Guid becaId, CancellationToken ct) => db.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT pg_advisory_xact_lock(hashtextextended({becaId.ToString()}, 45))", ct);

    public async Task<RevisionDeSuspension?> ObtenerAsync(Guid suspensionId, CancellationToken ct)
    {
        var revision = await db.Set<RevisionDeSuspension>().FindAsync([suspensionId], ct);
        if (revision is not null)
            registro.Anotar(revision);
        return revision;
    }

    public async Task<IReadOnlyList<RevisionDeSuspension>> VigentesPorBecaAsync(Guid becaId, CancellationToken ct) =>
        await db.Set<RevisionDeSuspension>()
            .Where(r => r.BecaId == becaId && r.Estado == EstadoDeRevisionDeSuspension.Vigente).ToListAsync(ct);

    public void Agregar(RevisionDeSuspension revision) => db.Add(revision);
    public void Agregar(AlertaDeRevisionDto alerta) => db.Add(alerta);

    public async Task<AplicarFechaDeRevisionModificada?> PosposicionAsync(Guid suspensionId, CancellationToken ct) =>
        await db.Set<AplicarFechaDeRevisionModificada>().FindAsync([suspensionId], ct);

    public void Conservar(AplicarFechaDeRevisionModificada evento)
    {
        var anterior = db.Set<AplicarFechaDeRevisionModificada>().Local
            .FirstOrDefault(c => c.SuspensionId == evento.SuspensionId);
        if (anterior is null)
            db.Add(evento);
        else
            db.Entry(anterior).CurrentValues.SetValues(evento);
    }

    public void RetirarPosposicion(Guid suspensionId)
    {
        var cambio = db.Set<AplicarFechaDeRevisionModificada>().Local.Single(c => c.SuspensionId == suspensionId);
        db.Remove(cambio);
    }

    public async Task<long> VersionDeCierreAsync(Guid becaId, CancellationToken ct) =>
        (await db.Set<CierreDeRevisionFila>().FindAsync([becaId], ct))?.Version ?? 0;

    public void ConservarCierre(Guid becaId, long version)
    {
        var anterior = db.Set<CierreDeRevisionFila>().Local.FirstOrDefault(c => c.BecaId == becaId);
        if (anterior is null)
            db.Add(new CierreDeRevisionFila { BecaId = becaId, Version = version });
        else
            anterior.Version = version;
    }

    private IQueryable<RevisionDeSuspension> RevisionesVigentes() =>
        from r in db.Set<RevisionDeSuspension>().AsNoTracking()
        join b in db.BecasParaPagos on r.BecaId equals b.BecaId
        where r.Estado == EstadoDeRevisionDeSuspension.Vigente && b.Estado == "Suspendida" &&
              b.ProgramaId == r.ProgramaId && EF.Property<Guid?>(b, MapeoDeRevisiones.SuspensionVigenteId) == r.SuspensionId
        select r;

    public async Task<IReadOnlyList<Guid>> CandidatasParaAviso(DateOnly hoy, PoliticaDeAvisos politica, CancellationToken ct)
    {
        var limite = hoy.AddDays(-Math.Min(politica.IntervaloEnDias, hoy.DayNumber));
        return await RevisionesVigentes()
            .Where(r => r.FechaDeRevision <= hoy && (r.UltimoAvisoHistoricoEn == null || r.UltimoAvisoHistoricoEn < hoy) &&
                        (r.UltimoAvisoEn == null || r.UltimoAvisoEn <= limite))
            .Select(r => r.SuspensionId).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AlertaDeRevisionDto>> AlertasVigentes(IReadOnlyCollection<Guid> programas, CancellationToken ct) =>
        await (from a in db.Set<AlertaDeRevisionDto>().AsNoTracking()
               join r in RevisionesVigentes() on a.SuspensionId equals r.SuspensionId
               where programas.Contains(r.ProgramaId)
               orderby a.GeneradaEn descending
               select a).ToListAsync(ct);

    public async Task<IReadOnlyList<AlertaDeRevisionDto>> AlertasVigentesTodas(CancellationToken ct) =>
        await (from a in db.Set<AlertaDeRevisionDto>().AsNoTracking()
               join r in RevisionesVigentes() on a.SuspensionId equals r.SuspensionId
               orderby a.GeneradaEn descending
               select a).ToListAsync(ct);
}
