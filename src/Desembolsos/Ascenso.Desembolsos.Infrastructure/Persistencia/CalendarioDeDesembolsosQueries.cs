using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

/// <summary>Lado de lectura: proyecta directo a DTOs, sin cargar agregados.</summary>
public sealed class CalendarioDeDesembolsosQueries
    : ICalendarioDeDesembolsosQueries, IDesembolsosProgramadosQueries, IDesembolsosPorResolverQueries
{
    private readonly DesembolsosDbContext _db;

    public CalendarioDeDesembolsosQueries(DesembolsosDbContext db) => _db = db;

    public async Task<IReadOnlyList<BecaPorProgramarDto>> ObtenerBecasPorProgramarAsync(
        PeriodoAcademico periodo, CancellationToken ct)
    {
        var anio = periodo.Anio;
        var numero = periodo.Numero;
        var activa = EstadoDeLaBeca.Activa.ToString();
        var renovada = EstadoDeLaBeca.Renovada.ToString();

        return await _db.BecasParaPagos.AsNoTracking()
            .Where(b => b.PeriodoAnio == anio && b.PeriodoNumero == numero
                        && (b.Estado == activa || b.Estado == renovada)
                        && !_db.Calendarios.Any(c =>
                            c.BecaId == b.BecaId && c.PeriodoAnio == anio && c.PeriodoNumero == numero))
            .OrderBy(b => b.ActualizadaEn)
            .Select(b => new BecaPorProgramarDto(
                b.BecaId, b.BecarioId, b.ProgramaId, b.MontoAprobadoDelPeriodo, b.Moneda, b.Periodo,
                _db.DatosDePago.Any(d => d.BecarioId == b.BecarioId)))
            .ToListAsync(ct);
    }

    public async Task<bool> TodosVanALaUniversidadAsync(BecaId becaId, CancellationToken ct)
    {
        var cancelado = EstadoDesembolso.Cancelado.ToString();
        var tipos = await (
                from d in _db.Desembolsos.AsNoTracking()
                join c in _db.Calendarios.AsNoTracking() on d.CalendarioId equals c.CalendarioId
                where c.BecaId == becaId.Valor && d.Estado != cancelado
                select d.DestinatarioTipo)
            .Distinct()
            .ToListAsync(ct);

        return tipos.Count == 1 && tipos[0] == TipoDeDestinatario.UniversidadAliada.ToString();
    }

    public Task<IReadOnlyList<DesembolsoProgramadoDto>> ObtenerProgramadosAsync(
        DateOnly? fecha, Guid? programaId, CancellationToken ct) =>
        ObtenerProgramadosAsync(fecha, programaId, null, null, ct);

    public async Task<IReadOnlyList<DesembolsoProgramadoDto>> ObtenerProgramadosAsync(
        DateOnly? fecha, Guid? programaId, Guid? becaId, PeriodoAcademico? periodo, CancellationToken ct)
    {
        var programado = EstadoDesembolso.Programado.ToString();
        var consulta =
            from d in _db.Desembolsos.AsNoTracking()
            join c in _db.Calendarios.AsNoTracking() on d.CalendarioId equals c.CalendarioId
            join b in _db.BecasParaPagos.AsNoTracking() on c.BecaId equals b.BecaId into becas
            from b in becas.DefaultIfEmpty()
            where d.Estado == programado
            select new
            {
                d.DesembolsoId,
                c.BecaId,
                c.BecarioId,
                c.PeriodoAnio,
                c.PeriodoNumero,
                ProgramaId = b != null ? (Guid?)b.ProgramaId : null,
                d.Monto,
                c.Moneda,
                d.FechaProgramada,
                d.DestinatarioTipo,
                d.DestinatarioId
            };

        if (fecha is { } fechaFiltro)
            consulta = consulta.Where(x => x.FechaProgramada == fechaFiltro);
        if (programaId is { } programaFiltro)
            consulta = consulta.Where(x => x.ProgramaId == programaFiltro);
        if (becaId is { } becaFiltro)
            consulta = consulta.Where(x => x.BecaId == becaFiltro);
        if (periodo is { } periodoFiltro)
            consulta = consulta.Where(x => x.PeriodoAnio == periodoFiltro.Anio && x.PeriodoNumero == periodoFiltro.Numero);

        return await consulta
            .OrderBy(x => x.FechaProgramada)
            .ThenBy(x => x.DesembolsoId)
            .Select(x => new DesembolsoProgramadoDto(
                x.DesembolsoId,
                x.BecaId,
                x.BecarioId,
                x.ProgramaId,
                x.Monto,
                x.Moneda,
                x.FechaProgramada,
                x.DestinatarioTipo,
                x.DestinatarioId))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<DesembolsoPorResolverDto>> ObtenerPorResolverAsync(
        Guid? programaId, CancellationToken ct)
    {
        var fallido = EstadoDesembolso.Fallido.ToString();
        var devuelto = EstadoDesembolso.Devuelto.ToString();

        var consulta =
            from d in _db.Desembolsos.AsNoTracking()
            join c in _db.Calendarios.AsNoTracking() on d.CalendarioId equals c.CalendarioId
            join b in _db.BecasParaPagos.AsNoTracking() on c.BecaId equals b.BecaId into becas
            from b in becas.DefaultIfEmpty()
            where (d.Estado == fallido || d.Estado == devuelto)
                  && !_db.Desembolsos.Any(h => h.DesembolsoOrigenId == d.DesembolsoId && !h.EsRemanenteParcial)
            select new
            {
                d.DesembolsoId,
                c.BecaId,
                c.BecarioId,
                ProgramaId = b != null ? (Guid?)b.ProgramaId : null,
                d.Estado,
                MontoPorResolver = d.Estado == devuelto ? (d.DevolucionMonto ?? d.Monto) : d.Monto,
                Moneda = d.Estado == devuelto ? (d.DevolucionMoneda ?? c.Moneda) : c.Moneda,
                d.FechaProgramada,
                FechaDelEvento = d.Estado == fallido
                    ? (d.FallaFecha ?? d.FechaProgramada)
                    : (d.DevolucionFecha ?? d.FechaProgramada),
                Motivo = (d.Estado == fallido ? d.FallaMotivo : d.DevolucionMotivo) ?? string.Empty,
                d.DevolucionReferencia,
                d.DestinatarioTipo,
                d.DestinatarioId
            };

        if (programaId is { } programaFiltro)
            consulta = consulta.Where(x => x.ProgramaId == programaFiltro);

        return await consulta
            .OrderBy(x => x.FechaDelEvento)
            .ThenBy(x => x.DesembolsoId)
            .Select(x => new DesembolsoPorResolverDto(
                x.DesembolsoId,
                x.BecaId,
                x.BecarioId,
                x.ProgramaId,
                x.Estado,
                x.MontoPorResolver,
                x.Moneda,
                x.FechaProgramada,
                x.FechaDelEvento,
                x.Motivo,
                x.DevolucionReferencia,
                x.DestinatarioTipo,
                x.DestinatarioId))
            .ToListAsync(ct);
    }

    public async Task<MontoDesembolsadoDto> ObtenerTotalDesembolsadoAsync(
        Guid? programaId, BecaId? becaId, CancellationToken ct)
    {
        var pagado = EstadoDesembolso.Pagado.ToString();
        var devuelto = EstadoDesembolso.Devuelto.ToString();
        var cancelado = EstadoDesembolso.Cancelado.ToString();

        var consulta =
            from d in _db.Desembolsos.AsNoTracking()
            join c in _db.Calendarios.AsNoTracking() on d.CalendarioId equals c.CalendarioId
            join b in _db.BecasParaPagos.AsNoTracking() on c.BecaId equals b.BecaId into becas
            from b in becas.DefaultIfEmpty()
            select new
            {
                c.BecaId,
                ProgramaId = b != null ? (Guid?)b.ProgramaId : null,
                c.Moneda,
                d.Estado,
                d.Monto,
                d.PagoMonto,
                d.DevolucionMonto
            };

        if (becaId is { } becaFiltro)
            consulta = consulta.Where(x => x.BecaId == becaFiltro.Valor);
        if (programaId is { } programaFiltro)
            consulta = consulta.Where(x => x.ProgramaId == programaFiltro);

        var filas = await consulta.ToListAsync(ct);
        if (filas.Count == 0)
            return new MontoDesembolsadoDto(0m, "USD");

        var moneda = filas[0].Moneda;
        var neto = filas.Sum(f => f.Estado == pagado
            ? (f.PagoMonto ?? f.Monto)
            : (f.Estado == devuelto || f.Estado == cancelado) && f.DevolucionMonto is { } dev
                ? (f.PagoMonto ?? f.Monto) - dev
                : 0m);

        return new MontoDesembolsadoDto(neto, moneda);
    }
}
