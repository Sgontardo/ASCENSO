using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Calendario;
using Ascenso.Administracion.Domain.Calendario;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Administracion.Infrastructure.Calendario;

internal sealed class CalendarioAcademicoRepository : ICalendarioAcademicoRepository
{
    private readonly AdministracionDbContext _db;

    public CalendarioAcademicoRepository(AdministracionDbContext db) => _db = db;

    public async Task<CalendarioAcademico> ObtenerAsync(CancellationToken ct = default)
    {
        var calendario = await _db.Calendarios.SingleOrDefaultAsync(c => c.Id == CalendarioAcademico.IdUnico, ct);
        if (calendario is not null)
            return calendario;

        // Primera vez: si dos solicitudes lo crean a la vez, la clave primaria deja pasar solo una (409 a la otra).
        calendario = CalendarioAcademico.Nuevo();
        _db.Calendarios.Add(calendario);
        return calendario;
    }
}

internal sealed class LecturaDelCalendario : ILecturaDelCalendario
{
    private readonly AdministracionDbContext _db;

    public LecturaDelCalendario(AdministracionDbContext db) => _db = db;

    private IQueryable<PeriodoAcademico> Periodos =>
        _db.Calendarios.AsNoTracking().SelectMany(c => c.Periodos);

    public async Task<IReadOnlyList<PeriodoDto>> ListarAsync(DateOnly? desde, DateOnly? hasta, CancellationToken ct = default)
    {
        var consulta = Periodos;
        if (desde is { } d) consulta = consulta.Where(p => p.Rango.Fin >= d);
        if (hasta is { } h) consulta = consulta.Where(p => p.Rango.Inicio <= h);
        var periodos = await consulta.OrderBy(p => p.Rango.Inicio).ToListAsync(ct);
        return periodos.Select(PeriodoDto.Desde).ToList();
    }

    public async Task<PeriodoDto?> ActualAsync(CancellationToken ct = default) =>
        await Periodos.Where(p => p.Estado == EstadoDePeriodo.Actual).FirstOrDefaultAsync(ct) is { } p ? PeriodoDto.Desde(p) : null;

    public async Task<PeriodoDto?> PorIdAsync(PeriodoId id, CancellationToken ct = default) =>
        await Periodos.Where(p => p.Id == id).FirstOrDefaultAsync(ct) is { } p ? PeriodoDto.Desde(p) : null;

    public async Task<PeriodoDto?> PorCodigoAsync(string codigo, CancellationToken ct = default)
    {
        var valor = CodigoDePeriodo.Crear(codigo);
        if (valor.EsFallo) return null;
        return await Periodos.Where(p => p.Codigo == valor.Valor).FirstOrDefaultAsync(ct) is { } p ? PeriodoDto.Desde(p) : null;
    }
}

/// <summary>
/// Fecha de hoy en la zona horaria de la Fundación (<c>Calendario:ZonaHoraria</c>, por defecto America/Caracas).
/// </summary>
public sealed class FechaDeLaFundacion : IFechaDeLaFundacion
{
    public const string ClaveZonaHoraria = "Calendario:ZonaHoraria";
    public const string ZonaPorDefecto = "America/Caracas";

    private readonly IReloj _reloj;
    private readonly TimeZoneInfo _zona;

    public FechaDeLaFundacion(IReloj reloj, IConfiguration configuracion)
    {
        _reloj = reloj;
        _zona = ZonaDesde(configuracion);
    }

    public DateOnly Hoy => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_reloj.Ahora, _zona).DateTime);

    public static TimeZoneInfo ZonaDesde(IConfiguration configuracion) =>
        TimeZoneInfo.FindSystemTimeZoneById(configuracion[ClaveZonaHoraria] is { Length: > 0 } zona ? zona : ZonaPorDefecto);
}

/// <summary>
/// Solo Development: ningún periodo está en uso. Las Áreas 1, 3 y 5 todavía no exponen la consulta de uso.
/// </summary>
internal sealed class ConsultaDeUsoDePeriodoSimulada : IConsultaDeUsoDePeriodo
{
    public const string ClaveUsar = "UsoDePeriodo:UsarSimulado";

    public Task<bool?> EstaLigadoAsync(CodigoDePeriodo codigo, CancellationToken ct = default) =>
        Task.FromResult<bool?>(false);
}

/// <summary>
/// Fuera de desarrollo, mientras las áreas no expongan la consulta de uso, no se puede verificar y por lo tanto no
/// se elimina ningún periodo (fallo cerrado, CA-78.6). Contrato pendiente de acordar con las Áreas 1, 3 y 5.
/// </summary>
internal sealed class ConsultaDeUsoDePeriodoNoDisponible : IConsultaDeUsoDePeriodo
{
    public Task<bool?> EstaLigadoAsync(CodigoDePeriodo codigo, CancellationToken ct = default) =>
        Task.FromResult<bool?>(null);
}
