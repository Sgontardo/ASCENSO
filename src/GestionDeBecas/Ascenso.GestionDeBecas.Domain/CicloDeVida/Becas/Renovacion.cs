using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public sealed record VentanaDeRenovacion(
    ProgramaId ProgramaId,
    Guid PeriodoAcademicoId,
    PeriodoAcademico Periodo,
    DateTimeOffset Desde,
    DateTimeOffset Hasta)
{
    public bool EstaAbiertaEn(DateTimeOffset instante) => Desde <= instante && instante <= Hasta;
}

public enum EstadoDeRenovacion
{
    PendienteDeEvaluacion,
    Aprobada,
    Rechazada,
}

public sealed class Renovacion
{
    internal Renovacion(Guid id, Guid periodoAcademicoId, PeriodoAcademico periodo, Dinero monto,
        Guid? reservaId = null, EstadoDeRenovacion estado = EstadoDeRenovacion.PendienteDeEvaluacion)
    {
        Id = id;
        PeriodoAcademicoId = periodoAcademicoId;
        Periodo = periodo;
        Monto = monto;
        ReservaId = reservaId;
        Estado = estado;
    }

    public Guid Id { get; }
    public Guid PeriodoAcademicoId { get; }
    public PeriodoAcademico Periodo { get; }
    public Dinero Monto { get; }
    public Guid? ReservaId { get; private set; }
    public EstadoDeRenovacion Estado { get; private set; }

    public Result ConfirmarReserva(Guid reservaId)
    {
        if (reservaId == Guid.Empty || (ReservaId.HasValue && ReservaId != reservaId)
            || (Estado != EstadoDeRenovacion.PendienteDeEvaluacion && ReservaId != reservaId))
            return new Error("Renovacion.ReservaInvalida", "La reserva no coincide con la operación de renovación.");

        ReservaId = reservaId;
        return Result.Exito();
    }

    internal void Aprobar() => Estado = EstadoDeRenovacion.Aprobada;
}
