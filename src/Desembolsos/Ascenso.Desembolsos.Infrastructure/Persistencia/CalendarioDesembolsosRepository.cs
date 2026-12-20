using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

public sealed class CalendarioDesembolsosRepository
    : ICalendarioDesembolsosRepository, ICalendarioPorDesembolsoRepository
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

    public async Task<CalendarioDeDesembolsos?> ObtenerPorDesembolsoAsync(
        DesembolsoId desembolsoId, CancellationToken ct)
    {
        var calendarioId = await _db.Desembolsos.AsNoTracking()
            .Where(d => d.DesembolsoId == desembolsoId.Valor)
            .Select(d => (Guid?)d.CalendarioId)
            .SingleOrDefaultAsync(ct);
        if (calendarioId is null)
            return null;

        var fila = await _db.Calendarios.AsNoTracking()
            .SingleOrDefaultAsync(c => c.CalendarioId == calendarioId.Value, ct);
        if (fila is null)
            return null;

        var desembolsos = await _db.Desembolsos.AsNoTracking()
            .Where(d => d.CalendarioId == fila.CalendarioId).ToListAsync(ct);
        return Reconstituir(fila, desembolsos);
    }

    public async Task<CalendarioDeDesembolsos?> ObtenerPorDesembolsoConBloqueoAsync(
        DesembolsoId desembolsoId, CancellationToken ct)
    {
        foreach (var entrada in _db.ChangeTracker.Entries()
                     .Where(e => e.Entity is CalendarioFila or DesembolsoFila)
                     .ToList())
        {
            entrada.State = EntityState.Detached;
        }

        var fila = await _db.Calendarios
            .FromSqlInterpolated($"""
                SELECT c.calendario_id, c.beca_id, c.becario_id, c.periodo, c.periodo_anio,
                       c.periodo_numero, c.modalidad, c.monto_aprobado, c.moneda,
                       c.creado_en, c.actualizado_en, c.xmin
                FROM desembolsos.calendarios_de_desembolsos AS c
                WHERE c.calendario_id = (
                    SELECT d.calendario_id
                    FROM desembolsos.desembolsos AS d
                    WHERE d.desembolso_id = {desembolsoId.Valor}
                )
                FOR UPDATE OF c
                """)
            .SingleOrDefaultAsync(ct);
        if (fila is null)
            return null;

        var desembolsos = await _db.Desembolsos
            .Where(d => d.CalendarioId == fila.CalendarioId)
            .ToListAsync(ct);
        return Reconstituir(fila, desembolsos);
    }

    internal async Task<IReadOnlyList<CalendarioDeDesembolsos>> BloquearPorBecaAsync(BecaId id, CancellationToken ct)
    {
        var filas = await _db.Calendarios.FromSqlInterpolated(
            $"SELECT *, xmin FROM desembolsos.calendarios_de_desembolsos WHERE beca_id = {id.Valor} ORDER BY calendario_id FOR UPDATE")
            .ToListAsync(ct);
        var resultado = new List<CalendarioDeDesembolsos>();
        foreach (var fila in filas)
        {
            var hijos = await _db.Desembolsos.Where(d => d.CalendarioId == fila.CalendarioId).ToListAsync(ct);
            resultado.Add(Reconstituir(fila, hijos));
        }
        return resultado;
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
            {
                _db.Desembolsos.Add(AFila(calendario.Id, d));
            }
            else
            {
                existente.Monto = d.Monto.Monto;
                existente.FechaProgramada = d.FechaProgramada;
                existente.Estado = d.Estado.ToString();
                existente.ConfirmadoEn = d.ConfirmadoEn;
                CopiarPago(existente, d.Pago);
                CopiarResolucion(existente, d);
            }
        }

        _registro.Anotar(calendario);
        return Task.CompletedTask;
    }

    private static DesembolsoFila AFila(CalendarioId calendarioId, Desembolso d)
    {
        var fila = new DesembolsoFila
        {
            DesembolsoId = d.Id.Valor,
            CalendarioId = calendarioId.Valor,
            Monto = d.Monto.Monto,
            FechaProgramada = d.FechaProgramada,
            DestinatarioTipo = d.Destinatario.Tipo.ToString(),
            DestinatarioId = d.Destinatario.Id,
            Estado = d.Estado.ToString(),
            DesembolsoOrigenId = d.DesembolsoOrigenId?.Valor,
            EsRemanenteParcial = d.EsRemanenteParcial,
            ConfirmadoEn = d.ConfirmadoEn
        };
        CopiarPago(fila, d.Pago);
        CopiarResolucion(fila, d);
        return fila;
    }

    private static void CopiarPago(DesembolsoFila fila, DatosDelPago? pago)
    {
        fila.PagoFecha = pago?.FechaDePago;
        fila.PagoMonto = pago?.Monto.Monto;
        fila.PagoMoneda = pago?.Monto.Moneda;
        fila.PagoMetodo = pago?.Metodo;
        fila.PagoReferencia = pago?.Referencia;
        fila.PagoDestinatarioTipo = pago?.Destinatario.Tipo.ToString();
        fila.PagoDestinatarioId = pago?.Destinatario.Id;
        fila.PagoCuentaDestinoEnmascarada = pago?.CuentaDestinoEnmascarada;
    }

    private static void CopiarResolucion(DesembolsoFila fila, Desembolso d)
    {
        fila.FallaFecha = d.Falla?.Fecha;
        fila.FallaMotivo = d.Falla?.Motivo.Valor;
        fila.FallidoEn = d.Falla?.RegistradaEn;

        fila.DevolucionFecha = d.Devolucion?.Fecha;
        fila.DevolucionMonto = d.Devolucion?.MontoDevuelto.Monto;
        fila.DevolucionMoneda = d.Devolucion?.MontoDevuelto.Moneda;
        fila.DevolucionMotivo = d.Devolucion?.Motivo.Valor;
        fila.DevolucionReferencia = d.Devolucion?.Referencia;
        fila.DevueltoEn = d.Devolucion?.RegistradaEn;

        fila.CausaDeCancelacion = d.CausaDeCancelacion?.ToString();
        fila.CanceladoEn = d.CanceladoEn;
    }

    private static Destinatario ReconstituirDestinatario(string tipo, Guid id) =>
        Enum.Parse<TipoDeDestinatario>(tipo) == TipoDeDestinatario.Becario
            ? Destinatario.ParaBecario(new BecarioId(id))
            : Destinatario.ParaUniversidad(new UniversidadId(id));

    private static DatosDelPago? ReconstituirPago(DesembolsoFila d, string monedaPorDefecto)
    {
        if (d.PagoFecha is not { } fecha
            || d.PagoMonto is not { } monto
            || d.PagoMetodo is null
            || d.PagoReferencia is null
            || d.PagoDestinatarioTipo is null
            || d.PagoDestinatarioId is not { } destinatarioId)
            return null;

        var basePago = DatosDelPago.Crear(
            fecha,
            Dinero.Crear(monto, d.PagoMoneda ?? monedaPorDefecto).Valor,
            d.PagoMetodo,
            d.PagoReferencia,
            ReconstituirDestinatario(d.PagoDestinatarioTipo, destinatarioId)).Valor;

        return d.PagoCuentaDestinoEnmascarada is { } cuenta ? basePago.ConCuentaDestino(cuenta) : basePago;
    }

    private static FallaRegistrada? ReconstituirFalla(DesembolsoFila d) =>
        d.FallaFecha is { } fecha && d.FallaMotivo is not null && d.FallidoEn is { } registradaEn
            ? new FallaRegistrada(fecha, MotivoDeFalla.Crear(d.FallaMotivo).Valor, registradaEn)
            : null;

    private static DevolucionRegistrada? ReconstituirDevolucion(DesembolsoFila d, string monedaPorDefecto) =>
        d.DevolucionFecha is { } fecha
        && d.DevolucionMonto is { } monto
        && d.DevolucionMotivo is not null
        && d.DevolucionReferencia is not null
        && d.DevueltoEn is { } registradaEn
            ? new DevolucionRegistrada(
                fecha,
                Dinero.Crear(monto, d.DevolucionMoneda ?? monedaPorDefecto).Valor,
                MotivoDeDevolucion.Crear(d.DevolucionMotivo).Valor,
                d.DevolucionReferencia,
                registradaEn)
            : null;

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
                ReconstituirDestinatario(d.DestinatarioTipo, d.DestinatarioId),
                Enum.Parse<EstadoDesembolso>(d.Estado),
                d.DesembolsoOrigenId is { } origen ? new DesembolsoId(origen) : null,
                ReconstituirPago(d, moneda),
                d.ConfirmadoEn,
                ReconstituirFalla(d),
                ReconstituirDevolucion(d, moneda),
                d.CausaDeCancelacion is { } causa ? Enum.Parse<CausaDeCancelacion>(causa) : null,
                d.CanceladoEn,
                d.EsRemanenteParcial)).ToList());
    }
}
