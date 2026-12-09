using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public static class BecaErrors
{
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

    public static Error EstadoFinal(EstadoBeca estado) =>
        new("Beca.EstadoFinal", $"La beca se encuentra en el estado final '{estado}' y no admite modificaciones.");

    public static Error TransicionNoPermitida(EstadoBeca desde, EstadoBeca hacia) =>
        new("Beca.TransicionNoPermitida", $"No se permite pasar la beca del estado '{desde}' a '{hacia}'.");
}
