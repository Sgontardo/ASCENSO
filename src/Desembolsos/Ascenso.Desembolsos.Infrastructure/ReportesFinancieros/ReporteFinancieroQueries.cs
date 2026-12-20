using Ascenso.Desembolsos.Application.ReportesFinancieros;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
namespace Ascenso.Desembolsos.Infrastructure.ReportesFinancieros;

// Contexto independiente: solo expone consultas y libera la conexión al terminar cada lote.
public sealed class DesembolsosLecturaDbContext(DbContextOptions<DesembolsosDbContext> opciones) : IAsyncDisposable, IDisposable
{
    readonly DesembolsosDbContext db = new(opciones);
    public Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> IniciarLectura(CancellationToken ct)
        => db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
    public IQueryable<BecaParaPagosFila> Becas => db.BecasParaPagos.AsNoTracking();
    public IQueryable<CalendarioFila> Calendarios => db.Calendarios.AsNoTracking();
    public IQueryable<DesembolsoFila> Pagos => db.Desembolsos.AsNoTracking();
    public ValueTask DisposeAsync() => db.DisposeAsync();
    public void Dispose() => db.Dispose();
}

public sealed class ReporteFinancieroQueries(DesembolsosLecturaDbContext db) : IReporteFinancieroQueries
{
    public async Task<CifrasLocales> Leer(Guid programa, string periodo, string moneda, CancellationToken ct)
    {
        var p = Domain.Comun.PeriodoAcademico.Crear(periodo).Valor;
        await using var lectura = await db.IniciarLectura(ct);
        var becas = db.Becas.Where(b => b.ProgramaId == programa);
        var actuales = becas.Where(b => b.PeriodoAnio == p.Anio && b.PeriodoNumero == p.Numero && b.Moneda == moneda);
        var estados = await actuales
            .GroupBy(b => b.Estado).Select(g => new { Estado = g.Key, N = g.Count() })
            .ToDictionaryAsync(x => x.Estado, x => x.N, ct);

        var pagos = from d in db.Pagos
                    join c in db.Calendarios on d.CalendarioId equals c.CalendarioId
                    join b in becas on c.BecaId equals b.BecaId
                    where c.PeriodoAnio == p.Anio && c.PeriodoNumero == p.Numero && c.Moneda == moneda
                    select d;
        var neto = await pagos.SumAsync(d => d.Estado == "Pagado" ? d.PagoMonto ?? d.Monto :
            (d.Estado == "Devuelto" || d.Estado == "Cancelado") && d.DevolucionMonto != null
                ? (d.PagoMonto ?? d.Monto) - d.DevolucionMonto.Value : 0m, ct);
        var sinResolver = pagos.Where(d => d.Estado == "Programado" || d.Estado == "Detenido" ||
                ((d.Estado == "Fallido" || d.Estado == "Devuelto") &&
                !db.Pagos.Any(h => h.DesembolsoOrigenId == d.DesembolsoId && !h.EsRemanenteParcial)));
        var porBeca = await (from d in sinResolver
                             join c in db.Calendarios on d.CalendarioId equals c.CalendarioId
                             join b in actuales on c.BecaId equals b.BecaId
                             // Solo el saldo calendarizado. Fallidos y devueltos se presentan como incidencias.
                             where (d.Estado == "Programado" || d.Estado == "Detenido") && b.Estado != "Revocada" && b.Estado != "Concluida"
                             group d by b.Estado into g
                             select new { Estado = g.Key, Monto = g.Sum(x => x.Monto) })
            .ToDictionaryAsync(x => x.Estado, x => x.Monto, ct);
        var pendientes = await sinResolver
            .GroupBy(d => d.Estado).Select(g => new
            {
                Estado = g.Key,
                N = g.Count(),
                Monto = g.Sum(d => d.Estado == "Devuelto" ? d.DevolucionMonto ?? d.Monto : d.Monto)
            })
            .ToListAsync(ct);
        var incidencias = pendientes.Where(x => x.Estado is "Fallido" or "Devuelto").ToArray();
        return new(neto, estados, pendientes.ToDictionary(x => x.Estado, x => x.Monto),
            incidencias.Sum(x => x.N), incidencias.Sum(x => x.Monto), porBeca);
    }
}
