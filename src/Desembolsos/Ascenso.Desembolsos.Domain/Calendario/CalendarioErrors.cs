using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Calendario;

public static class CalendarioErrors
{
    public static Error BecaNoActiva(EstadoDeBecaParaCalendario estado) =>
        new("Calendario.BecaNoActiva",
            $"Solo se programan desembolsos para becas Activas o Renovadas; la beca está {estado}.");

    public static readonly Error CompromisoNoAprobado =
        new("Calendario.CompromisoNoAprobado",
            "El programa exige compromiso aprobado y el de esta beca todavía no lo está.");

    public static readonly Error SinDatosDePago =
        new("Calendario.SinDatosDePago",
            "El becario no tiene datos de pago registrados; debe registrarlos antes de programar pagos a su nombre.");

    public static Error TopeExcedido(Dinero maximoDisponible) =>
        new("Calendario.TopeExcedido",
            $"La suma supera el monto aprobado del periodo. El máximo disponible es {maximoDisponible}.");

    public static Error FechaFueraDelPeriodo(DateOnly fecha, PeriodoDelCalendario periodo) =>
        new("Calendario.FechaFueraDelPeriodo",
            $"La fecha {fecha:yyyy-MM-dd} está fuera del periodo {periodo.Codigo} " +
            $"({periodo.FechaInicio:yyyy-MM-dd} a {periodo.FechaFin:yyyy-MM-dd}).");

    public static readonly Error MontoNoPositivo =
        new("Calendario.MontoNoPositivo", "Cada desembolso debe tener un monto mayor que cero.");

    public static readonly Error SinDesembolsos =
        new("Calendario.SinDesembolsos", "El calendario debe tener al menos un desembolso.");

    public static readonly Error MonedaDistinta =
        new("Calendario.MonedaDistinta", "Todos los desembolsos deben estar en la moneda del monto aprobado.");

    public static readonly Error PeriodoInconsistente =
        new("Calendario.PeriodoInconsistente", "El monto aprobado no corresponde al periodo del calendario.");

    public static readonly Error BecaInconsistente =
        new("Calendario.BecaInconsistente", "Las condiciones corresponden a otra beca distinta a la del calendario.");

    public static readonly Error YaProgramado =
        new("Calendario.YaProgramado",
            "La beca ya tiene un calendario en este periodo; agregue desembolsos al existente.");

    // ---- HU-43: confirmación de pagos ----

    public static readonly Error DatosDePagoIncompletos =
        new("Desembolso.DatosDePagoIncompletos",
            "Complete fecha de pago, monto mayor que cero, método, referencia y destinatario.");

    public static readonly Error YaProcesado =
        new("Desembolso.YaProcesado", "El desembolso ya no está Programado; otra operación lo procesó.");

    public static readonly Error FechaDePagoFutura =
        new("Desembolso.FechaDePagoFutura", "La fecha de pago no puede ser posterior al día de hoy.");

    public static Error MontoSuperaLoProgramado(Dinero programado) =>
        new("Desembolso.MontoSuperaLoProgramado",
            $"El monto pagado supera el monto programado ({programado}).");

    public static Error PagoParcialSinConfirmar(Dinero diferencia) =>
        new("Desembolso.PagoParcialSinConfirmar",
            $"El monto pagado es menor al programado; confirme que la diferencia ({diferencia}) quedará como un desembolso nuevo Programado.");

    public static Error BecaNoHabilitada(EstadoDeBecaParaCalendario estado, string? motivo) =>
        new("Calendario.BecaNoHabilitada",
            $"No se puede confirmar el pago: la beca está {estado}" +
            (string.IsNullOrWhiteSpace(motivo) ? "." : $" ({motivo})."));

    /// <summary>Fail-closed: si Seguimiento no responde, no se confirma ningún pago (RD-13).</summary>
    public static readonly Error EstadoDeBecaNoVerificable =
        new("Calendario.EstadoDeBecaNoVerificable",
            "No se pudo verificar el estado de la beca en Seguimiento; el pago no se confirmó y el desembolso sigue Programado.");

    public static readonly Error DesembolsoNoEncontrado =
        new("Calendario.DesembolsoNoEncontrado", "El desembolso no pertenece a este calendario.");

    // ---- HU-44: fallidos, devueltos y reprogramación ----

    public static Error TransicionNoPermitida(EstadoDesembolso actual, EstadoDesembolso destino) =>
        new("Desembolso.TransicionNoPermitida",
            $"El desembolso está {actual} y no puede pasar a {destino}.");

    public static readonly Error MotivoObligatorio =
        new("Desembolso.MotivoObligatorio", "El motivo es obligatorio.");

    public static readonly Error FechaObligatoria =
        new("Desembolso.FechaObligatoria", "La fecha es obligatoria.");

    public static readonly Error ReferenciaObligatoria =
        new("Desembolso.ReferenciaObligatoria", "La referencia bancaria de la devolución es obligatoria.");

    public static readonly Error MontoDeDevolucionNoPositivo =
        new("Desembolso.MontoDeDevolucionNoPositivo", "El monto devuelto debe ser mayor que cero.");

    public static Error DevolucionSuperaLoPagado(Dinero pagado) =>
        new("Desembolso.DevolucionSuperaLoPagado",
            $"El monto devuelto supera el monto pagado ({pagado}).");

    public static readonly Error YaResuelto =
        new("Desembolso.YaResuelto", "El desembolso ya fue reprogramado o cancelado.");
}