using Ascenso.GestionDeBecas.Application.Pausas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

internal sealed class ConsultasDePausa(GestionDeBecasDbContext db) : IConsultasDePausa
{
    public Task<CasoDePausa[]> Consultar(Guid? id, CancellationToken ct) =>
        (from p in db.Set<SolicitudDePausa>().AsNoTracking()
         join b in db.Becas.AsNoTracking() on p.BecaId equals b.Id
         where id == null ? p.Estado == EstadoSolicitudDePausa.Pendiente : p.Id == id
         orderby p.Inicio, p.Id
         select new CasoDePausa(p, b.ProgramaId, b.PersonaId)).ToArrayAsync(ct);

    public async Task<(Guid Solicitud, Guid Beca)[]> PorAplicar(DateOnly hoy, Guid? despues, CancellationToken ct)
    {
        var filas = await db.Set<SolicitudDePausa>().AsNoTracking()
            .Where(p => p.Estado == EstadoSolicitudDePausa.Aprobada && p.Inicio <= hoy &&
                p.AplicadaEn == null && p.NoAplicableEn == null && (!despues.HasValue || p.Id.CompareTo(despues.Value) > 0))
            .OrderBy(p => p.Id).Take(100).Select(p => new { p.Id, p.BecaId }).ToArrayAsync(ct);
        return filas.Select(p => (p.Id, p.BecaId)).ToArray();
    }
}
