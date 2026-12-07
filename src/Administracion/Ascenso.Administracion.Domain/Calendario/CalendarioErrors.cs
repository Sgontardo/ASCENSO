using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Calendario;

/// <summary>Errores esperados del calendario académico (HU-78), con códigos estables.</summary>
public static class CalendarioErrors
{
    public static Error CodigoInvalido(string codigo) => new("Validacion.CodigoDePeriodo",
        $"El código de periodo '{codigo}' no es válido: use el formato AAAA-N (por ejemplo, 2026-2).");

    public static readonly Error FechasInvertidas = new("Validacion.FechasDelPeriodo",
        "La fecha de inicio del periodo debe ser anterior a la fecha de fin.");

    public static Error CodigoRepetido(CodigoDePeriodo codigo) => new("Calendario.CodigoRepetido",
        $"Ya existe un periodo con el código {codigo}.");

    public static Error Solapamiento(CodigoDePeriodo otro) => new("Calendario.Solapamiento",
        $"Las fechas se solapan con el periodo {otro}.");

    public static Error PeriodoNoEncontrado(string codigo) => new("Calendario.PeriodoNoEncontrado",
        $"No existe el periodo {codigo}.");

    public static readonly Error PeriodoActualNoEncontrado = new("Calendario.PeriodoActualNoEncontrado",
        "Todavía no hay un periodo actual en el calendario.");

    public static Error AnteriorNoEditable(CodigoDePeriodo codigo) => new("Calendario.AnteriorNoEditable",
        $"El periodo {codigo} ya terminó (Anterior) y no se puede editar.");

    public static Error InicioDelActualNoEditable(CodigoDePeriodo codigo) => new("Calendario.InicioDelActualNoEditable",
        $"Del periodo actual {codigo} solo se puede cambiar la fecha de fin.");

    public static Error SoloFuturoEliminable(CodigoDePeriodo codigo) => new("Calendario.SoloFuturoEliminable",
        $"Solo se puede eliminar un periodo Futuro; {codigo} no lo es.");

    public static Error PeriodoEnUso(CodigoDePeriodo codigo) => new("Calendario.PeriodoEnUso",
        $"El periodo {codigo} tiene programas, ciclos o becas ligados y no se puede eliminar.");

    public static Error SoloFuturoActivable(CodigoDePeriodo codigo) => new("Calendario.SoloFuturoActivable",
        $"Solo se puede marcar como actual un periodo Futuro; {codigo} no lo es.");

    public static Error NoEsElSiguiente(CodigoDePeriodo codigo, CodigoDePeriodo siguiente) => new("Calendario.NoEsElSiguiente",
        $"Solo se puede adelantar el periodo siguiente ({siguiente}), no {codigo}.");

    public static readonly Error JustificacionRequerida = new("Validacion.Justificacion",
        "Para adelantar el periodo actual hace falta una justificación.");
}
