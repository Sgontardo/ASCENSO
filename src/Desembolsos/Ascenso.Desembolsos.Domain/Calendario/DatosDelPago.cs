using System.Globalization;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Calendario;

/// <summary>
/// Lo que el Administrador financiero registra al confirmar un desembolso (HU-43): fecha de pago, monto pagado,
/// método, referencia y destinatario. Guarda la identidad del destinatario, no sus datos bancarios (CA-41.6).
/// </summary>
public sealed record DatosDelPago
{
    public DateOnly FechaDePago { get; }
    public Dinero Monto { get; }
    public string Metodo { get; }
    public string Referencia { get; }
    public Destinatario Destinatario { get; }

    /// <summary>Cuenta destino enmascarada (últimos 4 dígitos) resuelta al confirmar (CA-41.6). No forma parte de la huella del OTP.</summary>
    public string? CuentaDestinoEnmascarada { get; }

    private DatosDelPago(
        DateOnly fechaDePago, Dinero monto, string metodo, string referencia, Destinatario destinatario,
        string? cuentaDestinoEnmascarada = null)
    {
        FechaDePago = fechaDePago;
        Monto = monto;
        Metodo = metodo;
        Referencia = referencia;
        Destinatario = destinatario;
        CuentaDestinoEnmascarada = cuentaDestinoEnmascarada;
    }

    /// <summary>HU-43 FA-1: todos los datos son obligatorios y el monto debe ser mayor que cero.</summary>
    public static Result<DatosDelPago> Crear(
        DateOnly? fechaDePago, Dinero? monto, string? metodo, string? referencia, Destinatario? destinatario)
    {
        if (fechaDePago is null
            || monto is not { EsPositivo: true }
            || string.IsNullOrWhiteSpace(metodo)
            || string.IsNullOrWhiteSpace(referencia)
            || destinatario is null)
            return CalendarioErrors.DatosDePagoIncompletos;

        return new DatosDelPago(fechaDePago.Value, monto.Value, metodo.Trim(), referencia.Trim(), destinatario);
    }

    /// <summary>Los mismos datos con la cuenta destino vigente al confirmar (solo últimos 4 dígitos).</summary>
    public DatosDelPago ConCuentaDestino(string cuentaEnmascarada) =>
        new(FechaDePago, Monto, Metodo, Referencia, Destinatario, cuentaEnmascarada);

    /// <summary>Forma canónica para calcular la huella del comprobante OTP.</summary>
    internal string Canonico() => string.Join('\u001F',
        FechaDePago.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        Monto.Monto.ToString("0.00", CultureInfo.InvariantCulture),
        Monto.Moneda,
        Metodo.ToUpperInvariant(),
        Referencia,
        ((int)Destinatario.Tipo).ToString(CultureInfo.InvariantCulture),
        Destinatario.Id.ToString("N"));
}