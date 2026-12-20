using System.Globalization;
using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using Ascenso.Desembolsos.Application.ReportesFinancieros;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
namespace Ascenso.Desembolsos.Infrastructure.ReportesFinancieros;

internal static class Contenido
{
    public static IEnumerable<string[]> Lineas(ReporteFinancieroDto[] filas, DateTimeOffset corte)
    {
        static string M(decimal? importe) => importe?.ToString("0.00", CultureInfo.InvariantCulture) ?? "Sin información";
        yield return ["ProgramaId", "Programa", "Periodo", "Moneda", "Fecha de corte UTC", "Concepto", "Detalle", "Valor"];
        foreach (var r in filas)
        {
            var p = r.Presupuesto;
            string[] F(string concepto, string valor, string detalle = "") =>
                [p.ProgramaId.ToString(), p.Nombre, p.Periodo, p.Moneda, corte.UtcDateTime.ToString("O"), concepto, detalle, valor];
            yield return F("Total", M(p.Total));
            yield return F("Comprometido", M(p.Comprometido));
            yield return F("Ofertas emitidas", M(p.OfertasEmitidas));
            yield return F("Becas sin desembolsar", M(p.BecasSinDesembolsar));
            yield return F("Renovaciones pendientes", M(p.RenovacionesPendientes));
            yield return F("Desembolsado", M(r.Local.Desembolsado));
            yield return F("Disponible", M(r.Disponible));
            yield return F("Liberado por revocación", M(p.LiberadoPorRevocacion));
            yield return F("Incidencias sin resolver", r.Local.PendientesDeResolver.ToString());
            yield return F("Monto por resolver", M(r.Local.MontoPorResolver));
            foreach (var a in p.Aportes) yield return F("Aporte neto", M(a.Neto), $"{a.DonanteId} {a.Nombre}");
            foreach (var b in r.Local.BecasPorEstadoActual) yield return F("Becas según réplica actual", b.Value.ToString(), b.Key);
            foreach (var d in r.Local.PendientePorEstado) yield return F("Desembolso pendiente", M(d.Value), d.Key);
            foreach (var b in r.Local.PendientePorEstadoDeBeca ?? []) yield return F("Pendiente por estado actual de beca", M(b.Value), b.Key);
        }
    }
}
public sealed class ExportadorCsv : IExportadorDeReporte
{
    public string Formato => "CSV";
    static string Campo(string? s)
    {
        s ??= "";
        if ((s.FirstOrDefault() is '\t' or '\r' || s.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@')
            && !decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
            s = "'" + s;
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }
    public byte[] Generar(ReporteFinancieroDto[] filas, DateTimeOffset corte) =>
        Encoding.UTF8.GetBytes(string.Join("\r\n", Contenido.Lineas(filas, corte).Select(l => string.Join(",", l.Select(Campo)))));
}

public sealed class ExportadorPdf : IExportadorDeReporte
{
    static ExportadorPdf() => QuestPDF.Settings.License = LicenseType.Community;
    public string Formato => "PDF";
    public byte[] Generar(ReporteFinancieroDto[] filas, DateTimeOffset corte) => Document.Create(doc =>
    {
        if (filas.Length == 0)
        {
            doc.Page(page =>
            {
                page.Margin(36);
                page.DefaultTextStyle(s => s.FontFamily("Lato").FontSize(10));
                page.Header().PaddingBottom(16).Column(c =>
                {
                    c.Item().Text("Estado financiero por programa").Bold().FontSize(18);
                    c.Item().Text($"Corte UTC {corte.UtcDateTime:O}").FontSize(9);
                });
                page.Content().Text("No se encontraron datos para los criterios seleccionados.");
                page.Footer().AlignRight().Text(x => x.CurrentPageNumber());
            });
            return;
        }
        foreach (var fila in filas) doc.Page(page =>
        {
            page.Margin(36);
            page.DefaultTextStyle(s => s.FontFamily("Lato").FontSize(10));
            page.Header().PaddingBottom(16).Column(c =>
            {
                c.Item().Text("Estado financiero por programa").Bold().FontSize(18);
                var p = fila.Presupuesto;
                c.Item().Text($"{p.Nombre} · {p.Periodo} · {p.Moneda}");
                c.Item().Text($"{p.ProgramaId} · Corte UTC {corte.UtcDateTime:O}").FontSize(9);
            });
            page.Content().Table(t =>
            {
                t.ColumnsDefinition(c => { c.RelativeColumn(3); c.RelativeColumn(4); c.RelativeColumn(2); });
                foreach (var linea in Contenido.Lineas([fila], corte))
                    foreach (var campo in linea.Skip(5))
                        t.Cell().BorderBottom(0.5f).BorderColor("#CED9DF").Padding(5).Text(campo);
            });
            page.Footer().AlignRight().Text(x => x.CurrentPageNumber());
        });
    }).GeneratePdf();
}
