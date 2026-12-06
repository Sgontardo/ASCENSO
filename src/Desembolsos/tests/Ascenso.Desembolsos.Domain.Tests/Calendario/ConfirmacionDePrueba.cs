using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

/// <summary>Ayudas compartidas por las pruebas de ConfirmarPago (HU-43).</summary>
internal static class ConfirmacionDePrueba
{
    public static readonly UsuarioId Administrador = UsuarioId.Nuevo();
    public static readonly DateOnly FechaDePago = new(2026, 2, 19);

    public static Dinero Usd(decimal monto) => Dinero.Crear(monto, "USD").Valor;

    public static Destinatario Becario => Destinatario.ParaBecario(DatosDePrueba.Becario);

    public static DatosDelPago Pago(
        decimal monto = 300m, DateOnly? fecha = null, string referencia = "REF-0001",
        string metodo = "Transferencia", Destinatario? destinatario = null) =>
        DatosDelPago.Crear(fecha ?? FechaDePago, Usd(monto), metodo, referencia, destinatario ?? Becario).Valor;

    public static EstadoBecaParaPagos Beca(
        EstadoDeBecaParaCalendario estado = EstadoDeBecaParaCalendario.Activa, string? motivo = null) =>
        new(CalendarioDePrueba.Beca, estado, motivo);

    /// <summary>Comprobante válido para estos datos exactos (misma huella que calculará el agregado).</summary>
    public static ComprobanteOtp Otp(
        DesembolsoId desembolso, DatosDelPago pago, bool confirmaPagoParcial = false,
        UsuarioId? actor = null, string operacion = OperacionesSensibles.ConfirmarDesembolso) =>
        new(operacion, (actor ?? Administrador).Valor,
            HuellaDeConfirmacionDePago.Calcular(desembolso, pago, confirmaPagoParcial),
            CalendarioDePrueba.Ahora);

    public static Result<ResultadoDeConfirmacion> Confirmar(
        CalendarioDeDesembolsos calendario, DesembolsoId desembolso, DatosDelPago pago,
        EstadoBecaParaPagos? beca = null, ComprobanteOtp? otp = null, bool sinOtp = false,
        bool confirmaPagoParcial = false) =>
        calendario.ConfirmarPago(
            desembolso, pago, beca ?? Beca(),
            sinOtp ? null : otp ?? Otp(desembolso, pago, confirmaPagoParcial),
            confirmaPagoParcial, Administrador, CalendarioDePrueba.Ahora);

    public static IEnumerable<DesembolsoPagado> Pagados(CalendarioDeDesembolsos c) =>
        c.EventosPendientes.OfType<DesembolsoPagado>();
}
