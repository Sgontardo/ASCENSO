using Xunit;
using Ascenso.Desembolsos.Application.ReportesFinancieros;

using Ascenso.Desembolsos.Infrastructure.ReportesFinancieros;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

using Ascenso.Desembolsos.Integration.Tests.Infraestructura;
[Collection(PostgresCollection.Nombre)]
public class LecturaTests(PostgresFixture pg)
{
    [Theory]
    [InlineData(300, 0)]
    [InlineData(100, 200)]
    public async Task LecturaDeReportes_ConDesembolsoDevuelto_IncluyeImporteDevuelto(int monto, int neto)
    {
        await using var db = pg.CrearContexto();
        var p = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        db.BecasParaPagos.Add(new() { BecaId = b, ProgramaId = p, Periodo = "2026-I", PeriodoAnio = 2026, PeriodoNumero = 1, Moneda = "USD", Estado = "Suspendida" });
        db.Calendarios.Add(new() { BecaId = b, CalendarioId = c, Periodo = "2026-I", PeriodoAnio = 2026, PeriodoNumero = 1, Moneda = "USD" });
        db.Desembolsos.Add(new() { CalendarioId = c, DesembolsoId = Guid.NewGuid(), Estado = "Detenido", Monto = 600 });
        db.Desembolsos.Add(new() { CalendarioId = c, DesembolsoId = Guid.NewGuid(), Estado = "Devuelto", PagoMonto = 300, DevolucionMonto = monto });
        await db.SaveChangesAsync();
        var r = await new ReporteFinancieroQueries(new(pg.Opciones())).Leer(p, "2026-1", "USD", default);
        Assert.Equal(neto, r.Desembolsado);
        Assert.Equal(1, r.PendientesDeResolver);
        Assert.Equal(monto, r.MontoPorResolver);
        Assert.Equal(1, r.BecasPorEstadoActual["Suspendida"]);
        Assert.Equal(600, r.PendientePorEstadoDeBeca!["Suspendida"]);
    }
}
