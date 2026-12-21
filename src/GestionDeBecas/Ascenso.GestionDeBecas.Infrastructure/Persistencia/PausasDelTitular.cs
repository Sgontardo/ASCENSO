using Ascenso.GestionDeBecas.Application.Pausas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

internal sealed class PausasDelTitular(GestionDeBecasDbContext db) : IPausasDelTitular
{
    public async Task<Result<Guid>> Seleccionar(Guid persona, Guid? beca, Guid? solicitud, CancellationToken ct)
    {
        if (persona == Guid.Empty) return Error.AccesoDenegado;
        var propias = db.Becas.AsNoTracking().Where(b => b.PersonaId == persona);
        if (beca.HasValue) propias = propias.Where(b => b.Id == beca.Value);
        if (solicitud.HasValue) propias = propias.Where(b => db.Set<SolicitudDePausa>()
            .Any(p => p.BecaId == b.Id && p.Id == solicitud.Value));
        var ids = await propias.Select(b => b.Id).Take(2).ToArrayAsync(ct);
        if (ids.Length == 0) return Error.NoEncontrado("Beca o solicitud inexistente.");
        if (ids.Length > 1) return Error.Validacion("Seleccione becaId.");
        return ids[0];
    }
}
