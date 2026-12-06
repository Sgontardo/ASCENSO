using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;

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

    /// <summary>
    /// HU-43 FA-1 a FA-3: validaciones de los datos del pago que se hacen antes de enviar el código
    /// (el desembolso sigue Programado, fecha no futura, monto no mayor al programado, diferencia aceptada).
    /// No evalúa la beca ni el OTP, y no cambia nada.
    /// </summary>
    public Result ValidarConfirmacion(
        DesembolsoId desembolsoId, DatosDelPago pago, bool confirmaPagoParcial, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(pago);
        var evaluacion = EvaluarPago(desembolsoId, pago, confirmaPagoParcial, ahora);
        return evaluacion.EsFallo ? evaluacion.Error : Result.Exito();
    }

    /// <summary>
    /// HU-43: confirma que un desembolso Programado se pagó (INV-CAL-04 a 06). Exige la beca Activa o Renovada (RD-13)
    /// y un comprobante OTP ligado a estos datos exactos (RN-11). Si el monto pagado es menor, la diferencia queda como
    /// un Programado nuevo con la misma fecha, en la misma operación. Si falla, el calendario no cambia ni registra eventos.
    /// No toca el presupuesto: lo hace el Área 3 al consumir <see cref="DesembolsoPagado"/>.
    /// </summary>
    public Result<ResultadoDeConfirmacion> ConfirmarPago(
        DesembolsoId desembolsoId,
        DatosDelPago pago,
        EstadoBecaParaPagos beca,
        ComprobanteOtp? comprobante,
        bool confirmaPagoParcial,
        UsuarioId actor,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(pago);
        ArgumentNullException.ThrowIfNull(beca);

        var evaluacion = EvaluarPago(desembolsoId, pago, confirmaPagoParcial, ahora, beca);
        if (evaluacion.EsFallo)
            return evaluacion.Error;
        var (desembolso, diferencia) = evaluacion.Valor;

        var otp = comprobante is null
            ? Result.Fallo(DatosDePagoErrors.OtpRequerido())
            : comprobante.Exigir(
                OperacionesSensibles.ConfirmarDesembolso, actor.Valor,
                HuellaDeConfirmacionDePago.Calcular(desembolsoId, pago, confirmaPagoParcial));
        if (otp.EsFallo)
            return otp.Error;

        Desembolso? restante = null;
        if (diferencia.EsPositivo)
        {
            restante = Desembolso.Programar(diferencia, desembolso.FechaProgramada, desembolso.Destinatario, desembolso.Id);
            _desembolsos.Add(restante);
        }

        desembolso.MarcarPagado(pago, ahora);

        Registrar(new DesembolsoPagado(
            BecaId, BecarioId, desembolso.Id, pago.Monto.Monto, pago.Monto.Moneda, pago.Referencia,
            pago.Destinatario.Tipo.ToString(), pago.Destinatario.Id, pago.CuentaDestinoEnmascarada, actor, ahora));
        if (restante is not null)
            RegistrarDesembolsoProgramado(restante, ahora);

        return new ResultadoDeConfirmacion(desembolso, restante);
    }

    /// <summary>Reglas comunes de validar y confirmar. Si se pasa la beca, también exige que esté habilitada.</summary>
    private Result<(Desembolso Desembolso, Dinero Diferencia)> EvaluarPago(
        DesembolsoId desembolsoId, DatosDelPago pago, bool confirmaPagoParcial, DateTimeOffset ahora,
        EstadoBecaParaPagos? beca = null)
    {
        var desembolso = _desembolsos.FirstOrDefault(d => d.Id == desembolsoId);
        if (desembolso is null)
            return CalendarioErrors.DesembolsoNoEncontrado;
        if (desembolso.Estado != EstadoDesembolso.Programado)
            return CalendarioErrors.YaProcesado;
        if (beca is not null && beca.BecaId != BecaId)
            return CalendarioErrors.BecaInconsistente;
        if (beca is { EstaHabilitada: false })
            return CalendarioErrors.BecaNoHabilitada(beca.Estado, beca.Motivo);
        if (pago.Monto.Moneda != desembolso.Monto.Moneda)
            return CalendarioErrors.MonedaDistinta;
        if (pago.FechaDePago > DateOnly.FromDateTime(ahora.Date))
            return CalendarioErrors.FechaDePagoFutura;
        if (pago.Monto > desembolso.Monto)
            return CalendarioErrors.MontoSuperaLoProgramado(desembolso.Monto);

        var diferencia = desembolso.Monto.Restar(pago.Monto).Valor;
        if (diferencia.EsPositivo && !confirmaPagoParcial)
            return CalendarioErrors.PagoParcialSinConfirmar(diferencia);

        return (desembolso, diferencia);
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
