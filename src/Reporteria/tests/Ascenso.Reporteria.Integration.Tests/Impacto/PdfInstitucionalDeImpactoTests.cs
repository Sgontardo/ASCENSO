using System.Text;
using System.Text.RegularExpressions;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Consentimientos;
using Ascenso.Reporteria.Domain.Impacto;
using Ascenso.Reporteria.Infrastructure.Impacto;

namespace Ascenso.Reporteria.Integration.Tests.Impacto;

/// <summary>Tarea 1.3 · HU-68: PDF 1.4 institucional con logotipo vectorial, secciones, privacidad y paginación.</summary>
public sealed class PdfInstitucionalDeImpactoTests
{
    private static readonly DateTimeOffset Corte = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly PeriodoDelReporte Periodo = new("2026-2", new DateOnly(2026, 7, 1), new DateOnly(2026, 12, 31));

    [Fact]
    public void GeneraPdfInstitucionalConLogotipoVectorialSeccionesYPrivacidadSinCompresion()
    {
        var reporte = ReporteConArquitecturaOculta();

        var bytes = new GeneradorDePdfDeImpacto().Generar(reporte);
        var texto = Encoding.Latin1.GetString(bytes);

        texto.Should().StartWith("%PDF-1.4");
        texto.Should().Contain("/MediaBox [0 0 595 842]");
        texto.Should().Contain("/Helvetica")
            .And.Contain("/Helvetica-Bold")
            .And.Contain("/WinAnsiEncoding");
        texto.Should().NotContain("/FlateDecode").And.NotContain("/Filter");

        texto.Should().Contain("FUNDACIÓN ASCENSO")
            .And.Contain("REPORTE DE IMPACTO PARA DONANTES")
            .And.Contain("0.0588 0.2392 0.4314 rg")
            .And.Contain("0.8314 0.6078 0.1647 rg")
            .And.Contain("RESUMEN EJECUTIVO")
            .And.Contain("PROGRAMA")
            .And.Contain("PERFILES AUTORIZADOS")
            .And.Contain("Escala académica normalizada")
            .And.Contain("0-20")
            .And.Contain("Privacidad")
            .And.Contain("RD-25")
            .And.Contain("anonimización")
            .And.Contain("Página 1 de");

        var contenido = texto[..texto.IndexOf("endobj", StringComparison.Ordinal)];
        contenido.Should().NotBeNullOrEmpty();
        texto.Should().Contain(" re").And.Contain(" m").And.Contain(" l").And.Contain(" S");

        texto.Should().Contain("Fundación Amiga").And.Contain("Becario 0");
        texto.Should().NotContain("Arquitectura");
        texto.ToLowerInvariant().Should().NotContain("ingreso familiar");
    }

    [Fact]
    public void GeneraVariasPaginasConPaginacionAutomaticaYNumeracionTotal()
    {
        var programas = new List<ProgramaParaElReporte>();
        var consentimientos = new Dictionary<Guid, ConsentimientoDePresentacion>();
        for (var p = 0; p < 10; p++)
        {
            var becas = Enumerable.Range(0, 6).Select(i => new BecaParaElReporte(Guid.NewGuid(), $"Becario {p}-{i}",
                "Universidad Central", "Ingeniería", 16.5m, false, false, false, null)).ToList();
            foreach (var beca in becas)
                consentimientos[beca.BecaId] = Consentimiento(beca, new[] { "Nombre", "Universidad", "Carrera", "Promedio" });
            programas.Add(new ProgramaParaElReporte(Guid.NewGuid(), 5_000m, 2_000m, 1_000m, becas));
        }
        var reporte = ReporteDeImpacto.Generar(Guid.NewGuid(), "Fundación Amiga", Periodo, programas, consentimientos, 5,
            UsuarioId.Nuevo(), null, Corte).Valor;

        var bytes = new GeneradorDePdfDeImpacto().Generar(reporte);
        var texto = Encoding.Latin1.GetString(bytes);

        texto.Should().StartWith("%PDF-1.4");
        var primera = Regex.Match(texto, @"Página 1 de (\d+)");
        primera.Success.Should().BeTrue();
        var total = primera.Groups[1].Value;
        int.Parse(total).Should().BeGreaterThan(1);
        texto.Should().Contain("Página 2 de " + total);
        Regex.Matches(texto, @"Página \d+ de " + total).Count.Should().Be(int.Parse(total));
        texto.Should().NotContain("/FlateDecode");
        texto.Should().Contain("Becario 9-5");
    }

    private static ReporteDeImpacto ReporteConArquitecturaOculta()
    {
        var becas = Enumerable.Range(0, 12).Select(i => new BecaParaElReporte(Guid.NewGuid(), $"Becario {i}", "UCV",
                "Ingeniería", 16m, false, false, false, null))
            .Concat(Enumerable.Range(0, 10).Select(i => new BecaParaElReporte(Guid.NewGuid(), $"Becario USB {i}", "USB",
                "Medicina", 18m, false, false, false, null)))
            .Concat(Enumerable.Range(0, 2).Select(i => new BecaParaElReporte(Guid.NewGuid(), $"Becario Arq {i}", "UCV",
                "Arquitectura", 15m, false, false, false, null)))
            .ToList();
        var consentimientos = new Dictionary<Guid, ConsentimientoDePresentacion>
        {
            [becas[0].BecaId] = Consentimiento(becas[0],
                new[] { "Nombre", "Universidad", "Carrera", "Promedio", "Testimonio" }, "La beca me abrió puertas.")
        };
        var programa = new ProgramaParaElReporte(Guid.NewGuid(), 20_000m, 15_000m, 6_000m, becas);
        return ReporteDeImpacto.Generar(Guid.NewGuid(), "Fundación Amiga", Periodo, new[] { programa }, consentimientos, 5,
            UsuarioId.Nuevo(), null, Corte).Valor;
    }

    private static ConsentimientoDePresentacion Consentimiento(BecaParaElReporte beca, string[] datos, string? testimonio = null)
    {
        var becario = Guid.NewGuid();
        return ConsentimientoDePresentacion.Otorgar(null, new BecaDelConsentimiento(beca.BecaId, becario, Guid.NewGuid(), "Activa", null),
            becario, datos, testimonio, Corte.AddDays(-30)).Valor;
    }
}
