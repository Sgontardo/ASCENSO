using Xunit;
using Ascenso.Desembolsos.Application.ReportesFinancieros;
using NSubstitute;

using Ascenso.Desembolsos.Infrastructure.ReportesFinancieros;
using UglyToad.PdfPig;

public class ExportadoresTests
{
    [Fact]
    public void ExportadoresDeReportes_CsvYPdf_ReflejanMismosImportes()
    {
        var r = new ReporteFinancieroDto(new(Guid.NewGuid(), "Programa", "2026-1", "USD", 50000, 20000, 0, 0, 0, []), new(12000, [], [], 0, 0));
        var corte = DateTimeOffset.UtcNow;
        using var pdf = PdfDocument.Open(new ExportadorPdf().Generar([r], corte));
        var texto = string.Concat(pdf.GetPages().Select(x => x.Text));
        var csv = System.Text.Encoding.UTF8.GetString(new ExportadorCsv().Generar([r], corte));
        foreach (var s in new[] { csv, texto })
        {
            Assert.Contains("18000", s);
            Assert.Contains("12000", s);
            Assert.DoesNotContain("BecarioId", s);
        }
    }

    [Fact]
    public void ExportadorCsv_ConFormulasYNulos_NeutralizaFormulasYSoportaNulos()
    {
        var r = new ReporteFinancieroDto(
            new(Guid.NewGuid(), "=1+1", "2026-1", "USD", 100, 0, 0, 0, 0, [new(Guid.NewGuid(), null!, 100)]),
            new(0, new() { ["\t+cmd"] = 1 }, [], 0, 0));
        var csv = System.Text.Encoding.UTF8.GetString(new ExportadorCsv().Generar([r], DateTimeOffset.UtcNow));
        Assert.Contains("\"'=1+1\"", csv);
        Assert.Contains("\"'\t+cmd\"", csv);
    }

    [Fact]
    public void ExportadorPdf_SinFilas_GeneraDocumentoValido()
    {
        var bytes = new ExportadorPdf().Generar([], DateTimeOffset.UtcNow);
        using var pdf = PdfDocument.Open(bytes);
        Assert.Equal(1, pdf.NumberOfPages);
        Assert.Contains("No se encontraron datos", pdf.GetPage(1).Text);
    }
}
