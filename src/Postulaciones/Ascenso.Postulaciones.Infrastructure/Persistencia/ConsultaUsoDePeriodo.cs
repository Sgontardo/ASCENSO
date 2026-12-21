using Ascenso.Postulaciones.Application.Ciclos;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

public sealed class ConsultaUsoDePeriodo(PostulacionesDbContext db) : IConsultaUsoDePeriodo
{
    public Task<bool> EstaEnUsoAsync(string codigo, CancellationToken ct = default) =>
        db.Ciclos.AsNoTracking().AnyAsync(c => c.PeriodoAcademico == codigo, ct);
}
