using Ascenso.Reporteria.Application.Exportaciones;
using Ascenso.Reporteria.Domain.Exportaciones;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Reporteria.Infrastructure.AuditoriaExterna;

/// <summary>
/// Lee las proyecciones para un programa (o todos) y un rango de días de la Fundación (UTC-4), ambos incluidos.
/// Los convenios son de las universidades, no de un programa: entran los vigentes en algún día del rango.
/// </summary>
internal sealed class DatosDeAuditoriaEnBase : IDatosDeAuditoria
{
    private static readonly TimeSpan DesfaseDeLaFundacion = TimeSpan.FromHours(-4);

    private readonly ReporteriaDbContext _db;

    public DatosDeAuditoriaEnBase(ReporteriaDbContext db) => _db = db;

    public async Task<ConteosDeAuditoria> ContarAsync(FiltrosDeAuditoria filtros, CancellationToken ct = default)
    {
        var datos = await LeerAsync(filtros, ct);
        var porTipo = TiposDeDocumento.Todos.ToDictionary(t => t, t => datos.Documentos.Count(d => d.Tipo == t));
        return new ConteosDeAuditoria(datos.Desembolsos.Count, datos.Aportes.Count, porTipo);
    }

    public async Task<DatosDelPaquete> LeerAsync(FiltrosDeAuditoria f, CancellationToken ct = default)
    {
        var inicio = new DateTimeOffset(f.Desde.ToDateTime(TimeOnly.MinValue), DesfaseDeLaFundacion).ToUniversalTime();
        var fin = new DateTimeOffset(f.Hasta.AddDays(1).ToDateTime(TimeOnly.MinValue), DesfaseDeLaFundacion).ToUniversalTime();
        var programa = f.ProgramaId;

        var desembolsos = await (
                from d in _db.Desembolsos.AsNoTracking()
                join b in _db.Becas.AsNoTracking() on d.BecaId equals b.BecaId into becas
                from b in becas.DefaultIfEmpty()
                where d.PagadoEn >= inicio && d.PagadoEn < fin
                where programa == null || b.ProgramaId == programa
                orderby d.PagadoEn
                select new DesembolsoDeAuditoria(d.DesembolsoId, b == null ? null : b.ProgramaId, d.BecaId, d.PagadoEn!.Value, d.Monto,
                    d.Moneda, d.Referencia, d.DestinatarioTipo, d.DestinatarioId, d.CuentaEnmascarada, d.MontoDevuelto))
            .ToListAsync(ct);

        var aportes = await _db.Aportes.AsNoTracking()
            .Where(a => a.RegistradoEn >= inicio && a.RegistradoEn < fin && (programa == null || a.ProgramaId == programa))
            .OrderBy(a => a.RegistradoEn)
            .Select(a => new AporteDeAuditoria(a.AporteId, a.ProgramaId, a.DonanteId, a.RegistradoEn, a.Monto, a.AjusteDe, a.Justificacion))
            .ToListAsync(ct);

        var conMovimiento = desembolsos.Count > 0 || aportes.Count > 0;
        var documentos = conMovimiento ? await Documentos(f, inicio, fin, desembolsos, ct) : new List<DocumentoDeSoporte>();
        var resumen = conMovimiento ? await Resumen(programa, desembolsos, aportes, ct) : new List<ResumenDePrograma>();
        return new DatosDelPaquete(resumen, desembolsos, aportes, documentos);
    }

    private async Task<List<DocumentoDeSoporte>> Documentos(FiltrosDeAuditoria f, DateTimeOffset inicio, DateTimeOffset fin,
        List<DesembolsoDeAuditoria> desembolsos, CancellationToken ct)
    {
        var programa = f.ProgramaId;
        var pagados = desembolsos.Select(d => d.DesembolsoId).ToList();
        var porPrograma = new[] { TiposDeDocumento.CartaDeOtorgamiento, TiposDeDocumento.ActaDelComite, TiposDeDocumento.CasoLimite };

        var filas = await _db.Documentos.AsNoTracking()
            .Where(d =>
                (d.Tipo == TiposDeDocumento.Comprobante && pagados.Contains(d.ReferenciaId))
                || (porPrograma.Contains(d.Tipo) && d.Fecha >= inicio && d.Fecha < fin && (programa == null || d.ProgramaId == programa))
                || (d.Tipo == TiposDeDocumento.Convenio && (d.VigenteDesde == null || d.VigenteDesde <= f.Hasta)
                    && (d.VigenteHasta == null ? d.Fecha < fin : d.VigenteHasta >= f.Desde)))
            .OrderBy(d => d.Tipo).ThenBy(d => d.Fecha)
            .ToListAsync(ct);

        var programaDe = desembolsos.ToDictionary(d => d.DesembolsoId, d => d.ProgramaId);
        return filas.Select(d => new DocumentoDeSoporte(d.Tipo, d.ReferenciaId,
                d.Tipo == TiposDeDocumento.Comprobante ? programaDe.GetValueOrDefault(d.ReferenciaId) : d.ProgramaId, d.Fecha, d.Descripcion))
            .ToList();
    }

    private async Task<List<ResumenDePrograma>> Resumen(Guid? programa, List<DesembolsoDeAuditoria> desembolsos,
        List<AporteDeAuditoria> aportes, CancellationToken ct)
    {
        var programas = desembolsos.Where(d => d.ProgramaId != null).Select(d => d.ProgramaId!.Value)
            .Concat(aportes.Select(a => a.ProgramaId))
            .Concat(programa is { } p ? new[] { p } : Array.Empty<Guid>())
            .Distinct().ToList();
        var presupuestos = await _db.Presupuestos.AsNoTracking().Where(x => programas.Contains(x.ProgramaId))
            .ToDictionaryAsync(x => x.ProgramaId, ct);

        var resumen = programas.Select(id =>
        {
            var presupuesto = presupuestos.GetValueOrDefault(id);
            var suyos = desembolsos.Where(d => d.ProgramaId == id).ToList();
            return new ResumenDePrograma(id, presupuesto?.Total, presupuesto?.Comprometido, presupuesto?.Desembolsado,
                presupuesto?.Disponible, presupuesto?.ActualizadoEn, aportes.Where(a => a.ProgramaId == id).Sum(a => a.Monto),
                suyos.Sum(d => d.Monto), suyos.Sum(d => d.MontoDevuelto));
        }).OrderBy(r => r.ProgramaId).ToList();

        // Pagos de becas cuya oferta todavía no llegó: se informan aparte para que los totales cuadren.
        var sinPrograma = desembolsos.Where(d => d.ProgramaId == null).ToList();
        if (sinPrograma.Count > 0)
            resumen.Add(new ResumenDePrograma(Guid.Empty, null, null, null, null, null, 0, sinPrograma.Sum(d => d.Monto),
                sinPrograma.Sum(d => d.MontoDevuelto)));
        return resumen;
    }
}
