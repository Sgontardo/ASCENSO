using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public sealed record EvaluacionAcademicaVigente(BecaId BecaId, Guid PeriodoAcademicoId, bool CumplePermanencia, decimal Promedio,
    bool HayConsecuenciaPendiente);

public enum MotivoDeDictamen
{
    Aprobable,
    EvaluacionNoDisponible,
    PermanenciaIncumplida,
    PromedioInsuficiente,
    ConsecuenciaPendiente,
    ReservaPendiente,
}

public sealed class DictamenDeRenovacion
{
    private DictamenDeRenovacion(Guid renovacionId, Guid periodoEvaluadoId, Guid? reservaId, MotivoDeDictamen motivo)
    {
        RenovacionId = renovacionId;
        PeriodoEvaluadoId = periodoEvaluadoId;
        ReservaId = reservaId;
        Motivo = motivo;
    }

    public Guid RenovacionId { get; }
    public Guid PeriodoEvaluadoId { get; }
    public Guid? ReservaId { get; }
    public MotivoDeDictamen Motivo { get; }

    public static DictamenDeRenovacion Evaluar(Beca beca, Renovacion renovacion,
        EvaluacionAcademicaVigente? evaluacion, decimal minimo)
    {
        var motivo = evaluacion switch
        {
            null => MotivoDeDictamen.EvaluacionNoDisponible,
            _ when evaluacion.BecaId != beca.Id || evaluacion.PeriodoAcademicoId != beca.PeriodoAcademicoId
                || evaluacion.Promedio is < 0 or > 20 || minimo is < 0 or > 20 =>
                MotivoDeDictamen.EvaluacionNoDisponible,
            _ when !evaluacion.CumplePermanencia => MotivoDeDictamen.PermanenciaIncumplida,
            _ when evaluacion.Promedio < minimo => MotivoDeDictamen.PromedioInsuficiente,
            _ when evaluacion.HayConsecuenciaPendiente => MotivoDeDictamen.ConsecuenciaPendiente,
            _ when renovacion.Resultado != ResultadoDeReserva.Reservado || renovacion.ReservaId is null => MotivoDeDictamen.ReservaPendiente,
            _ => MotivoDeDictamen.Aprobable,
        };

        return new DictamenDeRenovacion(renovacion.Id, beca.PeriodoAcademicoId, renovacion.ReservaId, motivo);
    }
}
