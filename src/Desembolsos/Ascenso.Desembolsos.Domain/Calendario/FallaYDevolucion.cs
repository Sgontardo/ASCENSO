using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Calendario;

/// <summary>Acción esperada del becario ante fallas o devoluciones bancarias (HU-44 decisión 5).</summary>
public static class AccionesDeNotificacion
{
    public const string VerificarDatosDePago = "Verificar sus datos de pago";
}

/// <summary>Motivo obligatorio por el que una transferencia programada no llegó a salir (HU-44 FA-1, INV-CAL-07).</summary>
public sealed record MotivoDeFalla
{
    public string Valor { get; }

    private MotivoDeFalla(string valor) => Valor = valor;

    public static Result<MotivoDeFalla> Crear(string? motivo) =>
        string.IsNullOrWhiteSpace(motivo)
            ? CalendarioErrors.MotivoObligatorio
            : new MotivoDeFalla(motivo.Trim());

    public override string ToString() => Valor;
}

/// <summary>Datos que conserva el desembolso cuando queda Fallido (HU-44 FA-1).</summary>
public sealed record FallaRegistrada(DateOnly Fecha, MotivoDeFalla Motivo, DateTimeOffset RegistradaEn);

/// <summary>Motivo obligatorio por el que un pago confirmado regresó del banco (HU-44 FA-2, INV-CAL-07).</summary>
public sealed record MotivoDeDevolucion
{
    public string Valor { get; }

    private MotivoDeDevolucion(string valor) => Valor = valor;

    public static Result<MotivoDeDevolucion> Crear(string? motivo) =>
        string.IsNullOrWhiteSpace(motivo)
            ? CalendarioErrors.MotivoObligatorio
            : new MotivoDeDevolucion(motivo.Trim());

    public override string ToString() => Valor;
}

/// <summary>Datos que conserva el desembolso cuando queda Devuelto (HU-44).</summary>
public sealed record DevolucionRegistrada(
    DateOnly Fecha, Dinero MontoDevuelto, MotivoDeDevolucion Motivo, string Referencia, DateTimeOffset RegistradaEn);

/// <summary>Motivo por el que un desembolso pendiente pasa a Cancelado (HU-44, HU-47, HU-48).</summary>
public enum CausaDeCancelacion
{
    Revocacion = 1,
    Conclusion,
    PeriodoCerrado
}

/// <summary>
/// Resultado de resolver un desembolso Fallido o Devuelto: o bien se creó un <see cref="Nuevo"/> desembolso
/// (Programado o Detenido) conservando el <see cref="Origen"/>, o bien se canceló el <see cref="Origen"/> por fin de beca.
/// </summary>
public sealed record ResultadoDeReprogramacion(Desembolso Origen, Desembolso? Nuevo)
{
    public bool FueCancelado => Nuevo is null;
}
