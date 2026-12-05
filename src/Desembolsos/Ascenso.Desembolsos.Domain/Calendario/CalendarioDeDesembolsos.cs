using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Calendario;

/// <summary>
/// Raíz del agregado: un calendario por beca y periodo. Protege la suma de todos sus desembolsos
/// (INV-CAL-01), que un Desembolso aislado no puede garantizar.
/// </summary>
public sealed class CalendarioDeDesembolsos : RaizDeAgregado
{
    private readonly List<Desembolso> _desembolsos = new();

    private CalendarioDeDesembolsos(
        CalendarioId id, BecaId becaId, BecarioId becarioId, PeriodoAcademico periodo,
        ModalidadDePago modalidad, Dinero montoAprobadoDelPeriodo)
    {
        Id = id;
        BecaId = becaId;
        BecarioId = becarioId;
        Periodo = periodo;
        Modalidad = modalidad;
        MontoAprobadoDelPeriodo = montoAprobadoDelPeriodo;
    }

    public CalendarioId Id { get; }
    public BecaId BecaId { get; }
    public BecarioId BecarioId { get; }
    public PeriodoAcademico Periodo { get; }
    public ModalidadDePago Modalidad { get; }
    public Dinero MontoAprobadoDelPeriodo { get; }
    public IReadOnlyList<Desembolso> Desembolsos => _desembolsos;

    /// <summary>Fábrica: no existe un calendario que viole INV-CAL-01 a 03. No consume presupuesto (H2).</summary>
    public static Result<CalendarioDeDesembolsos> Programar(
        CondicionesParaProgramar condiciones,
        MontoAprobado aprobado,
        PeriodoDelCalendario periodo,
        ModalidadDePago modalidad,
        IReadOnlyList<DesembolsoPropuesto> propuestas,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(condiciones);
        ArgumentNullException.ThrowIfNull(aprobado);
        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentNullException.ThrowIfNull(propuestas);

        if (propuestas.Count == 0)
            return CalendarioErrors.SinDesembolsos;
        if (aprobado.Periodo != periodo.Codigo)
            return CalendarioErrors.PeriodoInconsistente;

        var error = EvaluarCondiciones(condiciones, propuestas.Any(p => !p.Destinatario.EsUniversidadAliada))
                    ?? ValidarPropuestas(propuestas, aprobado.Monto, periodo, Dinero.Cero(aprobado.Monto.Moneda));
        if (error is not null)
            return error;

        var calendario = new CalendarioDeDesembolsos(
            CalendarioId.Nuevo(), condiciones.BecaId, condiciones.BecarioId,
            aprobado.Periodo, modalidad, aprobado.Monto);

        foreach (var p in propuestas)
            calendario._desembolsos.Add(Desembolso.Programar(p.Monto, p.Fecha, p.Destinatario));

        var total = calendario._desembolsos.Aggregate(Dinero.Cero(aprobado.Monto.Moneda), (acc, d) => acc + d.Monto);

        calendario.Registrar(new CalendarioDeDesembolsosProgramado(
            condiciones.BecaId, condiciones.BecarioId, aprobado.Periodo.Codigo, modalidad.ToString(),
            total.Monto, total.Moneda, calendario._desembolsos.Count, ahora));

        foreach (var d in calendario._desembolsos)
            calendario.RegistrarDesembolsoProgramado(d, ahora);

        return calendario;
    }

    /// <summary>
    /// HU-42 FA-6: agrega un desembolso mientras Programado + Detenido + Pagado no superen el monto aprobado.
    /// Si falla, el calendario no cambia y no registra eventos.
    /// </summary>
    public Result AgregarDesembolso(
        CondicionesParaProgramar condiciones,
        PeriodoDelCalendario periodo,
        Dinero monto,
        DateOnly fecha,
        Destinatario destinatario,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(condiciones);
        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentNullException.ThrowIfNull(destinatario);

        if (condiciones.BecaId != BecaId)
            return CalendarioErrors.BecaInconsistente;
        if (periodo.Codigo != Periodo)
            return CalendarioErrors.PeriodoInconsistente;

        var propuesta = new DesembolsoPropuesto(monto, fecha, destinatario);
        var error = EvaluarCondiciones(condiciones, !destinatario.EsUniversidadAliada)
                    ?? ValidarPropuestas(new[] { propuesta }, MontoAprobadoDelPeriodo, periodo, Comprometido());
        if (error is not null)
            return error;

        var desembolso = Desembolso.Programar(monto, fecha, destinatario);
        _desembolsos.Add(desembolso);
        RegistrarDesembolsoProgramado(desembolso, ahora);
        return Result.Exito();
    }

    /// <summary>Solo para repositorios y pruebas: recompone un calendario existente, sin eventos ni validaciones.</summary>
    internal static CalendarioDeDesembolsos Reconstituir(
        CalendarioId id, BecaId becaId, BecarioId becarioId, PeriodoAcademico periodo,
        ModalidadDePago modalidad, Dinero montoAprobadoDelPeriodo, IEnumerable<Desembolso> desembolsos)
    {
        var calendario = new CalendarioDeDesembolsos(id, becaId, becarioId, periodo, modalidad, montoAprobadoDelPeriodo);
        calendario._desembolsos.AddRange(desembolsos);
        return calendario;
    }

    /// <summary>Suma de lo que cuenta contra el tope: Programado + Detenido + Pagado (decisión 3).</summary>
    private Dinero Comprometido() =>
        _desembolsos
            .Where(d => d.Estado.CuentaEnElTope())
            .Aggregate(Dinero.Cero(MontoAprobadoDelPeriodo.Moneda), (acc, d) => acc + d.Monto);

    private void RegistrarDesembolsoProgramado(Desembolso d, DateTimeOffset ahora) =>
        Registrar(new DesembolsoProgramado(
            BecaId, BecarioId, d.Id, d.Monto.Monto, d.Monto.Moneda,
            d.FechaProgramada, d.Destinatario.Tipo.ToString(), d.Destinatario.Id, ahora));

    /// <summary>INV-CAL-03. Los datos de pago solo se exigen si algún desembolso va al becario.</summary>
    private static Error? EvaluarCondiciones(CondicionesParaProgramar condiciones, bool algunoVaAlBecario)
    {
        if (!condiciones.EstadoDeLaBeca.PermiteProgramar())
            return CalendarioErrors.BecaNoActiva(condiciones.EstadoDeLaBeca);
        if (!condiciones.CompromisoSatisfecho)
            return CalendarioErrors.CompromisoNoAprobado;
        if (algunoVaAlBecario && !condiciones.DatosDePagoDisponibles)
            return CalendarioErrors.SinDatosDePago;
        return null;
    }

    /// <summary>INV-CAL-02 (moneda, monto, fecha) e INV-CAL-01 (tope sobre lo ya comprometido).</summary>
    private static Error? ValidarPropuestas(
        IReadOnlyList<DesembolsoPropuesto> propuestas, Dinero aprobado, PeriodoDelCalendario periodo, Dinero comprometido)
    {
        foreach (var p in propuestas)
        {
            if (p.Monto.Moneda != aprobado.Moneda)
                return CalendarioErrors.MonedaDistinta;
            if (!p.Monto.EsPositivo)
                return CalendarioErrors.MontoNoPositivo;
            if (!periodo.Contiene(p.Fecha))
                return CalendarioErrors.FechaFueraDelPeriodo(p.Fecha, periodo);
        }

        var nuevo = propuestas.Aggregate(Dinero.Cero(aprobado.Moneda), (acc, p) => acc + p.Monto);
        if (comprometido + nuevo <= aprobado)
            return null;

        var restar = aprobado.Restar(comprometido);
        return CalendarioErrors.TopeExcedido(restar.EsExito ? restar.Valor : Dinero.Cero(aprobado.Moneda));
    }
}
