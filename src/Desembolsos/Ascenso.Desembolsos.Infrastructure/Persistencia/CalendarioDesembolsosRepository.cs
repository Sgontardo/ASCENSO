using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

public sealed class CalendarioDesembolsosRepository : ICalendarioDesembolsosRepository
{
    private readonly DesembolsosDbContext _db;
    private readonly RegistroDeAgregados _registro;
    private readonly IReloj _reloj;

    public CalendarioDesembolsosRepository(DesembolsosDbContext db, RegistroDeAgregados registro, IReloj reloj)
    {
        _db = db;
        _registro = registro;
        _reloj = reloj;
    }

    // Siempre por (año, número): "2026-1" y "2026-I" son el mismo periodo.
    public Task<bool> ExisteAsync(BecaId becaId, PeriodoAcademico periodo, CancellationToken ct) =>
        _db.Calendarios.AsNoTracking().AnyAsync(
            c => c.BecaId == becaId.Valor && c.PeriodoAnio == periodo.Anio && c.PeriodoNumero == periodo.Numero, ct);

    public async Task<CalendarioDeDesembolsos?> ObtenerPorBecaYPeriodoAsync(
        BecaId becaId, PeriodoAcademico periodo, CancellationToken ct)
    {
        var fila = await _db.Calendarios.AsNoTracking().SingleOrDefaultAsync(
            c => c.BecaId == becaId.Valor && c.PeriodoAnio == periodo.Anio && c.PeriodoNumero == periodo.Numero, ct);
        if (fila is null)
            return null;

        var desembolsos = await _db.Desembolsos.AsNoTracking()
            .Where(d => d.CalendarioId == fila.CalendarioId).ToListAsync(ct);
        return Reconstituir(fila, desembolsos);
    }

    /// <summary>Con tracking: EF conserva el xmin original del calendario y de sus desembolsos.</summary>
    public async Task<CalendarioDeDesembolsos?> ObtenerParaActualizarAsync(
        BecaId becaId, PeriodoAcademico periodo, CancellationToken ct)
    {
        var fila = await _db.Calendarios.SingleOrDefaultAsync(
            c => c.BecaId == becaId.Valor && c.PeriodoAnio == periodo.Anio && c.PeriodoNumero == periodo.Numero, ct);
        if (fila is null)
            return null;

        var desembolsos = await _db.Desembolsos.Where(d => d.CalendarioId == fila.CalendarioId).ToListAsync(ct);
        return Reconstituir(fila, desembolsos);
    }

    public Task AgregarAsync(CalendarioDeDesembolsos calendario, CancellationToken ct)
    {
        var ahora = _reloj.Ahora;
        _db.Calendarios.Add(new CalendarioFila
        {
            CalendarioId = calendario.Id.Valor,
            BecaId = calendario.BecaId.Valor,
            BecarioId = calendario.BecarioId.Valor,
            Periodo = calendario.Periodo.Codigo,
            PeriodoAnio = calendario.Periodo.Anio,
            PeriodoNumero = calendario.Periodo.Numero,
            Modalidad = calendario.Modalidad.ToString(),
            MontoAprobado = calendario.MontoAprobadoDelPeriodo.Monto,
            Moneda = calendario.MontoAprobadoDelPeriodo.Moneda,
            CreadoEn = ahora,
            ActualizadoEn = ahora
        });

        foreach (var d in calendario.Desembolsos)
            _db.Desembolsos.Add(AFila(calendario.Id, d));

        _registro.Anotar(calendario);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Solo modifica el contexto. Marca actualizado_en como modificada aunque el valor coincida: así EF siempre
    /// emite el UPDATE del calendario con "WHERE xmin = original", y dos cambios simultáneos no pueden
    /// superar el tope (agregar un desembolso solo inserta filas hijas y xmin no se comprobaría).
    /// </summary>
    public Task ActualizarAsync(CalendarioDeDesembolsos calendario, CancellationToken ct)
    {
        var fila = _db.Calendarios.Local.SingleOrDefault(c => c.CalendarioId == calendario.Id.Valor)
            ?? throw new InvalidOperationException(
                "El calendario no está en seguimiento: cárguelo con ObtenerParaActualizarAsync antes de actualizar.");

        fila.ActualizadoEn = _reloj.Ahora;
        _db.Entry(fila).Property(c => c.ActualizadoEn).IsModified = true;

        foreach (var d in calendario.Desembolsos)
        {
            var existente = _db.Desembolsos.Local.FirstOrDefault(x => x.DesembolsoId == d.Id.Valor);
            if (existente is null)
                _db.Desembolsos.Add(AFila(calendario.Id, d));
            else
                existente.Estado = d.Estado.ToString();
        }

        _registro.Anotar(calendario);
        return Task.CompletedTask;
    }

    private static DesembolsoFila AFila(CalendarioId calendarioId, Desembolso d) => new()
    {
        DesembolsoId = d.Id.Valor,
        CalendarioId = calendarioId.Valor,
        Monto = d.Monto.Monto,
        FechaProgramada = d.FechaProgramada,
        DestinatarioTipo = d.Destinatario.Tipo.ToString(),
        DestinatarioId = d.Destinatario.Id,
        Estado = d.Estado.ToString(),
        DesembolsoOrigenId = d.DesembolsoOrigenId?.Valor
    };

    private static CalendarioDeDesembolsos Reconstituir(CalendarioFila fila, IEnumerable<DesembolsoFila> desembolsos)
    {
        var moneda = fila.Moneda;
        return CalendarioDeDesembolsos.Reconstituir(
            new CalendarioId(fila.CalendarioId),
            new BecaId(fila.BecaId),
            new BecarioId(fila.BecarioId),
            PeriodoAcademico.Crear(fila.Periodo).Valor,
            Enum.Parse<ModalidadDePago>(fila.Modalidad),
            Dinero.Crear(fila.MontoAprobado, moneda).Valor,
            desembolsos.OrderBy(d => d.FechaProgramada).Select(d => Desembolso.Reconstituir(
                new DesembolsoId(d.DesembolsoId),
                Dinero.Crear(d.Monto, moneda).Valor,
                d.FechaProgramada,
                Enum.Parse<TipoDeDestinatario>(d.DestinatarioTipo) == TipoDeDestinatario.Becario
                    ? Destinatario.ParaBecario(new BecarioId(d.DestinatarioId))
                    : Destinatario.ParaUniversidad(new UniversidadId(d.DestinatarioId)),
                Enum.Parse<EstadoDesembolso>(d.Estado),
                d.DesembolsoOrigenId is { } origen ? new DesembolsoId(origen) : null)).ToList());
    }
}
