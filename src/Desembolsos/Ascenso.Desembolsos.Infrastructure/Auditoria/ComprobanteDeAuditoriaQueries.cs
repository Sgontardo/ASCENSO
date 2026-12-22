using Ascenso.Desembolsos.Application.Auditoria;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Auditoria;

/// <summary>
/// Lado de lectura del comprobante de auditoría (CQRS). Consulta solo desembolsos, calendarios y la réplica
/// de becas para el programa; nunca lee DatosDePago (NumeroCifrado/TitularIdentificacion), bitácora ni OTP.
/// </summary>
public sealed class ComprobanteDeAuditoriaQueries : IComprobanteDeAuditoriaQueries
{
    private readonly DesembolsosDbContext _db;
    private readonly GeneradorComprobanteAuditoriaPdf _generador;

    public ComprobanteDeAuditoriaQueries(DesembolsosDbContext db, GeneradorComprobanteAuditoriaPdf generador)
    {
        _db = db;
        _generador = generador;
    }

    public async Task<ArchivoDeAuditoriaDto?> ObtenerAsync(Guid desembolsoId, CancellationToken ct = default)
    {
        var fila = await (
            from d in _db.Desembolsos.AsNoTracking()
            join c in _db.Calendarios.AsNoTracking() on d.CalendarioId equals c.CalendarioId
            join b in _db.BecasParaPagos.AsNoTracking() on c.BecaId equals b.BecaId into becas
            from b in becas.DefaultIfEmpty()
            where d.DesembolsoId == desembolsoId
            select new
            {
                d.DesembolsoId,
                c.BecaId,
                ProgramaId = b != null ? (Guid?)b.ProgramaId : null,
                c.Periodo,
                d.Estado,
                d.ConfirmadoEn,
                d.PagoFecha,
                d.PagoMonto,
                d.PagoMoneda,
                d.PagoMetodo,
                d.PagoReferencia,
                d.PagoDestinatarioTipo,
                d.PagoDestinatarioId,
                d.PagoCuentaDestinoEnmascarada,
                d.DevolucionFecha,
                d.DevolucionMonto,
                d.DevolucionMoneda,
                d.DevolucionMotivo,
                d.DevolucionReferencia
            }).SingleOrDefaultAsync(ct);

        if (fila is null
            || fila.ConfirmadoEn is not { } confirmadoEn
            || fila.PagoFecha is not { } fechaDePago
            || fila.PagoMonto is not { } pagoMonto
            || string.IsNullOrWhiteSpace(fila.PagoReferencia))
            return null;

        var datos = new DatosDelComprobanteDeAuditoria(
            fila.DesembolsoId,
            fila.BecaId,
            fila.ProgramaId,
            fila.Periodo,
            fila.Estado,
            fechaDePago,
            confirmadoEn,
            pagoMonto,
            fila.PagoMoneda,
            fila.PagoMetodo,
            fila.PagoReferencia,
            fila.PagoDestinatarioTipo,
            fila.PagoDestinatarioId,
            fila.PagoCuentaDestinoEnmascarada,
            fila.DevolucionFecha,
            fila.DevolucionMonto,
            fila.DevolucionMoneda,
            fila.DevolucionMotivo,
            fila.DevolucionReferencia);

        return new ArchivoDeAuditoriaDto(
            _generador.Generar(datos),
            $"comprobante-desembolso-{desembolsoId:D}.pdf",
            "application/pdf");
    }
}
