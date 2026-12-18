using System.Text.Json;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Microsoft.EntityFrameworkCore;
namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

internal record EvaluacionFila(Guid Id, Guid SeguimientoId, Guid ReporteId, string Resultado,
    string ResultadosCondiciones, ConsecuenciaDePermanencia? Consecuencia, DateTimeOffset EvaluadaEn, bool Discrepancia)
{
    public EvaluacionPermanencia Restaurar() => new(Id, SeguimientoId, ReporteId, EvaluadaEn,
        JsonSerializer.Deserialize<ResultadoDeCondicion[]>(ResultadosCondiciones)!, Consecuencia, Discrepancia);
}

internal sealed class EvaluacionesDePermanencia(GestionDeBecasDbContext db)
{
    public async Task Restaurar(SeguimientoAcademico s, bool discrepancia, CancellationToken ct)
    {
        var filas = await db.Set<EvaluacionFila>().AsNoTracking().Where(e => e.SeguimientoId == s.Id)
            .OrderBy(e => e.EvaluadaEn).ToListAsync(ct);
        var actual = filas.SingleOrDefault(x => x.ReporteId == s.Vigente?.Id);
        var propuesta = actual == null ? null : await db.Set<ConsecuenciaPropuesta>().SingleOrDefaultAsync(
            x => x.SeguimientoId == s.Id && x.Origen == "Evaluacion" && x.OrigenId == actual.Id, ct);
        s.RestaurarPermanencia(filas.Select(x => x.Restaurar()), propuesta, discrepancia);
    }

    public void Guardar(SeguimientoAcademico s)
    {
        if (s.PropuestaCerrada is { } anterior)
        {
            var fila = db.Set<ConsecuenciaPropuesta>().Local.Single(x => x.Id == anterior.Id);
            db.Entry(fila).CurrentValues.SetValues(anterior);
        }
        if (s.EvaluacionVigente is not { } e) return;
        db.Add(new EvaluacionFila(e.Id, s.Id, e.ReporteId, e.Resultado,
            JsonSerializer.Serialize(e.Resultados), e.Consecuencia, e.EvaluadaEn, e.Discrepancia));
        if (s.PropuestaNueva != null) db.Add(s.PropuestaNueva);
    }
}
