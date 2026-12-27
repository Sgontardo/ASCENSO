using Xunit;
using Ascenso.Desembolsos.Application.ReportesFinancieros;
using NSubstitute;

public class CalculadorTests
{
    [Fact]
    public void CalculadorDeReporte_ConDesembolsosVarios_CalculaEstadosYSaldos()
    {
        var p = new Presupuesto(Guid.NewGuid(), "Programa", "2026-1", "USD", 50000, 10000, 9600, 400, 600, []);
        var r = Calculador.Consolidar(p, new(12000, new() { ["Suspendida"] = 1, ["Revocada"] = 1 },
            new() { ["Detenido"] = 600 }, 1, 300), null);
        Assert.Equal(18000m, r!.Disponible);
        Assert.Equal(600m, r.Presupuesto.LiberadoPorRevocacion);
        Assert.Equal(600, r.Local.PendientePorEstado["Detenido"]);
        Assert.Null(Calculador.Consolidar(p, r.Local, Guid.NewGuid()));
        Assert.Null(Calculador.Consolidar(p with { Aportes = [] }, new(0, [], [], 0, 0), null));
    }

    [Fact]
    public void CalculadorDeReporte_ConAportesPorDonante_IncluyeSoloDosDeCinco()
    {
        var id = Guid.NewGuid();
        var filas = Enumerable.Range(0, 5).Select(i => Calculador.Consolidar(
            new(Guid.NewGuid(), "A", "2026-1", "USD", 100, 0, 0, 0, 0, [new(i < 2 ? id : Guid.NewGuid(), "D", 100)]),
            new(0, [], [], 0, 0), id));
        Assert.Equal(2, filas.Count(x => x != null));
    }

    [Fact]
    public void CalculadorDeReporte_AlValidarExportacion_VerificaFormatoYTamano()
    {
        var c = new Criterios([Guid.NewGuid()], ["2026-1"], null, true, null);
        Assert.False(c.Valido);
        Assert.True((c with { Exportar = false }).Valido);
        Assert.False((c with { Exportar = false, Formato = "PDF" }).Valido);
        Assert.True((c with { Exportar = true, Formato = "csv" }).Valido);
        Assert.Equal("CSV", (c with { Exportar = true, Formato = " csv " }).FormatoNormalizado);
        Assert.False((c with { Exportar = false, Periodos = ["2026-1", "2026-I"] }).Valido);
        Assert.False((c with { Exportar = false, Periodos = ["ayer"] }).Valido);
        Assert.True((c with { Programas = null }).Grande);
        Assert.True((c with { Periodos = ["2026-1", "2026-2"] }).Grande);
    }
}
