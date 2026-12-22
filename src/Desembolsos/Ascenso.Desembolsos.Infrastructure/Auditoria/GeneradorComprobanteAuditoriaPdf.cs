using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Ascenso.Desembolsos.Infrastructure.Auditoria;

/// <summary>Datos del comprobante de auditoría, ya sin datos sensibles (RD-25, CA-72.4).</summary>
public sealed record DatosDelComprobanteDeAuditoria(
    Guid DesembolsoId,
    Guid BecaId,
    Guid? ProgramaId,
    string Periodo,
    string Estado,
    DateOnly FechaDePago,
    DateTimeOffset ConfirmadoEn,
    decimal PagoMonto,
    string? PagoMoneda,
    string? PagoMetodo,
    string PagoReferencia,
    string? PagoDestinatarioTipo,
    Guid? PagoDestinatarioId,
    string? PagoCuentaDestinoEnmascarada,
    DateOnly? DevolucionFecha,
    decimal? DevolucionMonto,
    string? DevolucionMoneda,
    string? DevolucionMotivo,
    string? DevolucionReferencia);

/// <summary>
/// Genera el ComprobanteDeDesembolso en PDF para Reportería usando QuestPDF (licencia Community).
/// Nunca recibe ni imprime números de cuenta completos, titularidades ni códigos OTP.
/// </summary>
public sealed class GeneradorComprobanteAuditoriaPdf
{
    static GeneradorComprobanteAuditoriaPdf() => QuestPDF.Settings.License = LicenseType.Community;

    private static string Numero(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture);

    public byte[] Generar(DatosDelComprobanteDeAuditoria d)
    {
        var cuenta = string.IsNullOrWhiteSpace(d.PagoCuentaDestinoEnmascarada)
            ? "No registrada"
            : d.PagoCuentaDestinoEnmascarada;

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(s => s.FontFamily("Lato").FontSize(10));
                page.Header().PaddingBottom(16).Column(c =>
                {
                    c.Item().Text("Comprobante de desembolso").Bold().FontSize(18);
                    c.Item().Text("Documento de auditoría · cuenta destino enmascarada").FontSize(9);
                });
                page.Content().Column(col =>
                {
                    col.Spacing(4);
                    col.Item().Text($"DesembolsoId: {d.DesembolsoId:D}");
                    col.Item().Text($"BecaId: {d.BecaId:D}");
                    if (d.ProgramaId is { } programaId)
                        col.Item().Text($"ProgramaId: {programaId:D}");
                    col.Item().Text($"Periodo: {d.Periodo}");
                    col.Item().Text($"Estado: {d.Estado}");
                    col.Item().Text($"FechaDePago: {d.FechaDePago.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
                    col.Item().Text($"ConfirmadoEn (UTC): {d.ConfirmadoEn.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture)}");
                    col.Item().Text($"PagoMonto: {Numero(d.PagoMonto)}");
                    col.Item().Text($"PagoMoneda: {d.PagoMoneda ?? "No registrada"}");
                    col.Item().Text($"PagoMetodo: {d.PagoMetodo ?? "No registrada"}");
                    col.Item().Text($"PagoReferencia: {d.PagoReferencia}");
                    col.Item().Text($"PagoDestinatarioTipo: {d.PagoDestinatarioTipo ?? "No registrada"}");
                    col.Item().Text($"PagoDestinatarioId: {d.PagoDestinatarioId?.ToString("D") ?? "No registrada"}");
                    col.Item().Text($"PagoCuentaDestinoEnmascarada: {cuenta}");

                    if (d.DevolucionMonto is { } devolucionMonto)
                    {
                        col.Item().PaddingTop(12).Text("Devolución").Bold().FontSize(12);
                        col.Item().Text($"DevolucionFecha: {d.DevolucionFecha?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "No registrada"}");
                        col.Item().Text($"DevolucionMonto: {Numero(devolucionMonto)}");
                        col.Item().Text($"DevolucionMoneda: {d.DevolucionMoneda ?? d.PagoMoneda ?? "No registrada"}");
                        col.Item().Text($"DevolucionMotivo: {d.DevolucionMotivo ?? "No registrada"}");
                        col.Item().Text($"DevolucionReferencia: {d.DevolucionReferencia ?? "No registrada"}");
                        col.Item().Text($"NetoPagado: {Numero(d.PagoMonto - devolucionMonto)}");
                    }
                });
                page.Footer().AlignRight().Text(x => x.CurrentPageNumber());
            });
        }).GeneratePdf();
    }
}
