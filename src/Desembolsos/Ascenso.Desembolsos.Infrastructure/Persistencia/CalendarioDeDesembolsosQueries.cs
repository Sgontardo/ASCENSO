using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

/// <summary>Lado de lectura: proyecta directo a DTOs, sin cargar agregados.</summary>
public sealed class CalendarioDeDesembolsosQueries
    : ICalendarioDeDesembolsosQueries, IDesembolsosProgramadosQueries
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

    public async Task<IReadOnlyList<DesembolsoProgramadoDto>> ObtenerProgramadosAsync(
        DateOnly? fecha, Guid? programaId, CancellationToken ct)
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
}
