using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Consentimientos;
using Ascenso.Reporteria.Domain.Impacto;

namespace Ascenso.Reporteria.Domain.Tests.Impacto;

/// <summary>Tarea 3.4 · contrato §2.6: el redondeo a 2 decimales es solo de presentación, nunca en la agregación.</summary>
public class RedondeoDePromediosTests
{
    private static readonly DateTimeOffset Corte = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly PeriodoDelReporte Periodo = new("2026-2", new DateOnly(2026, 7, 1), new DateOnly(2026, 12, 31));

    private static BecaParaElReporte Beca(decimal promedio, string nombre = "Becario") =>
        new(Guid.NewGuid(), nombre, "UCV", "Ingeniería", promedio, false, false, false, null);

    private static ConsentimientoDePresentacion Consentimiento(BecaParaElReporte beca, string[] datos)
    {
        var becario = Guid.NewGuid();
        return ConsentimientoDePresentacion.Otorgar(null, new BecaDelConsentimiento(beca.BecaId, becario, Guid.NewGuid(), "Activa", null),
            becario, datos, null, Corte.AddDays(-30)).Valor;
    }

    [Fact]
    public void PerfilRedondeaADosDecimalesAwayFromZeroYElAgregadoUsaElValorSinRedondear()
    {
        var becas = new List<BecaParaElReporte>
        {
            Beca(16.004m, "Becario 0"), Beca(16.004m, "Becario 1"), Beca(16.005m, "Becario 2"),
            Beca(16.005m, "Becario 3"), Beca(16.005m, "Becario 4")
        };
        var consentimientos = new Dictionary<Guid, ConsentimientoDePresentacion>
        {
            [becas[2].BecaId] = Consentimiento(becas[2], new[] { "Promedio" })
        };

        var reporte = ReporteDeImpacto.Generar(Guid.NewGuid(), "Fundación Amiga", Periodo,
            new[] { new ProgramaParaElReporte(Guid.NewGuid(), 1_000m, 0m, 0m, becas) }, consentimientos, 5,
            UsuarioId.Nuevo(), null, Corte).Valor;

        reporte.Contenido.Perfiles.Should().ContainSingle().Which.Promedio.Should().Be(16.01m);
        // Promedio exacto = 16.0046 -> 16.00; si se redondearan los individuales antes de agregar daría 16.01.
        reporte.Contenido.Programas.Single().PromedioAgregado.Should().Be(16.00m);
    }
}
