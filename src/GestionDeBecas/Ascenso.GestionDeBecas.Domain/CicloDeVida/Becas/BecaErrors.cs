using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public static class BecaErrors
{
    public static readonly Error RevocacionInvalida =
        new("Beca.RevocacionInvalida", "Indique una causa válida y un motivo de revocación.");

    public static readonly Error IdentificadorRequerido =
        new("Beca.IdentificadorRequerido", "Todos los identificadores de otorgamiento de la beca son obligatorios.");

    public static readonly Error PeriodoRequerido =
        new("Beca.PeriodoRequerido", "El periodo académico inicial de la beca es obligatorio.");

    public static readonly Error PeriodoAcademicoIdRequerido =
        new("Beca.PeriodoAcademicoIdRequerido", "El identificador del periodo académico en el calendario es obligatorio.");

    public static readonly Error MontoDebeSerPositivo =
        new("Beca.MontoDebeSerPositivo", "El monto aprobado del periodo debe ser mayor a cero.");

    public static readonly Error DuracionInvalida =
        new("Beca.DuracionInvalida", "La duración de la beca debe ser de al menos un periodo académico.");

    public static readonly Error BaseFinancieraAmbigua =
        Error.Conflicto("Base financiera sin verificar. Recupere la base y reintente.");

    public static readonly Error TipoDeSuspensionInvalido =
        new("Beca.TipoDeSuspensionInvalido", "El tipo de suspensión no es válido.");

    public static readonly Error MotivoDeSuspensionRequerido =
        new("Beca.MotivoDeSuspensionRequerido", "La suspensión requiere un motivo.");

    public static readonly Error AccionEsperadaRequerida =
        new("Beca.AccionEsperadaRequerida", "La suspensión requiere una acción esperada.");

    public static readonly Error FechaDeRevisionInvalida =
        new("Beca.FechaDeRevisionInvalida", "Indique una fecha de revisión futura o marque la revisión como indefinida.");

    public static Error EstadoFinal(EstadoBeca estado) =>
        new("Beca.EstadoFinal", $"La beca se encuentra en el estado final '{estado}' y no admite modificaciones.");

    public static Error TransicionNoPermitida(EstadoBeca desde, EstadoBeca hacia) =>
        new("Beca.TransicionNoPermitida", $"No se permite pasar la beca del estado '{desde}' a '{hacia}'.");
}
