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
}
