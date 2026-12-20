using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using C = Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia;
namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

internal sealed class Consecuencias(GestionDeBecasDbContext db) : IConsecuencias
{
    internal static IQueryable<ReferenciaPropuesta> Referencias(GestionDeBecasDbContext db, Guid? propuesta)
        => from p in db.Set<ConsecuenciaPropuesta>().AsNoTracking()
           join s in db.Set<SeguimientoFila>() on p.SeguimientoId equals s.Id
           join b in db.Becas on s.BecaId equals b.Id
           where propuesta == null ? p.Estado == "Pendiente" : p.Id == propuesta
           orderby p.PropuestaEn, p.Id
           select new ReferenciaPropuesta(p, b.Id, b.PersonaId, b.BecarioId, b.ProgramaId, b.UniversidadId, b.Estado, b.VersionDeEstado);

    public Task<ReferenciaPropuesta?> Buscar(Guid id, CancellationToken ct) => Referencias(db, id).SingleOrDefaultAsync(ct);

    public async Task<PropuestaBloqueada?> Bloquear(Guid seguimiento, Guid propuesta, Guid beca, CancellationToken ct)
    {
        var fila = await db.Set<SeguimientoFila>().FromSqlInterpolated(
            $"SELECT *, xmin FROM seguimientos_academicos WHERE id={seguimiento} AND beca_id={beca} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (fila == null) return null;
        var p = await db.Set<ConsecuenciaPropuesta>().FromSqlInterpolated(
            $"SELECT * FROM consecuencias_propuestas WHERE id={propuesta} AND seguimiento_id={seguimiento} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        return p == null ? null : new(new(fila.Id, beca, fila.PeriodoAcademicoId, fila.Periodo, fila.Limite, []), p);
    }

    public void Guardar(SeguimientoAcademico seguimiento)
    {
        var cambio = seguimiento.Decidida ?? throw new InvalidOperationException("Se requiere una decisión.");
        var anterior = db.Set<ConsecuenciaPropuesta>().Local.Single(p => p.Id == cambio.Id);
        db.Entry(anterior).CurrentValues.SetValues(cambio);
        db.Set<SeguimientoFila>().Local.Single(s => s.Id == seguimiento.Id).Version++;
        db.RegistrarAgregado(seguimiento);
    }
}
