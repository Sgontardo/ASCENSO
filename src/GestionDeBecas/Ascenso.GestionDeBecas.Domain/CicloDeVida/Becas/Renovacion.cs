using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public sealed record VentanaDeRenovacion(
    ProgramaId ProgramaId,
    Guid PeriodoAcademicoId,
    PeriodoAcademico Periodo,
    DateTimeOffset Desde,
    DateTimeOffset Hasta)
{
    public bool EstaAbiertaEn(DateTimeOffset instante) => Desde < Hasta && Desde <= instante && instante <= Hasta;
}

public enum EstadoDeRenovacion
{
    PendienteDeEvaluacion,
    Aprobada,
    Rechazada,
}

public sealed class Renovacion
{
    internal Renovacion(Guid id, Guid periodoAcademicoId, PeriodoAcademico periodo, Dinero? monto,
        Guid? reservaId = null, EstadoDeRenovacion estado = EstadoDeRenovacion.PendienteDeEvaluacion,
        ResultadoDeReserva? resultado = null, Guid? coordinadorId = null)
    {
        Id = id;
        PeriodoAcademicoId = periodoAcademicoId;
        Periodo = periodo;
        Monto = monto;
        CoordinadorId = coordinadorId;
        Resultado = resultado ?? (reservaId != null ? ResultadoDeReserva.Reservado :
            monto == null ? ResultadoDeReserva.MontoPendienteDeCalcular : ResultadoDeReserva.ReservaSolicitada);
        ReservaId = reservaId;
        Estado = estado;
    }

    public Guid Id { get; }
    public Guid PeriodoAcademicoId { get; }
    public PeriodoAcademico Periodo { get; }
    public Guid? CoordinadorId { get; }
    public ResultadoDeReserva Resultado { get; private set; }
    public Dinero? Monto { get; }
    public Guid? ReservaId { get; private set; }
    public EstadoDeRenovacion Estado { get; private set; }

    internal Result ConfirmarReserva(Guid? reservaId)
    {
        if (Resultado != ResultadoDeReserva.ReservaSolicitada || reservaId == Guid.Empty ||
            ReservaId.HasValue || Estado != EstadoDeRenovacion.PendienteDeEvaluacion)
            return new Error("Renovacion.ReservaInvalida", "La reserva no coincide con la operación de renovación.");

        ReservaId = reservaId;
        Resultado = reservaId.HasValue ? ResultadoDeReserva.Reservado : ResultadoDeReserva.SinReserva;
        return Result.Exito();
    }

    public bool LiberacionPendiente { get; internal set; }
    public DecisionDeRenovacion? Decision { get; internal set; }
    internal void Decidir(EstadoDeRenovacion estado, ContextoDeDecision contexto, DictamenDeRenovacion? dictamen, string? motivo)
    {
        Estado = estado;
        Decision = new(contexto.ActorId, contexto.Instante, motivo, dictamen?.Evaluacion, dictamen?.Minimo, dictamen?.Motivo.ToString());
    }
}

public sealed record DecisionDeRenovacion(Guid Actor, DateTimeOffset Instante, string? Motivo,
    EvaluacionAcademicaVigente? Evaluacion, decimal? Minimo, string? Dictamen)
{
}
