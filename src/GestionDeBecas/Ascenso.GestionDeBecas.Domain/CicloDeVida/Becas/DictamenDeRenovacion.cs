using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public sealed record EvaluacionAcademicaVigente(BecaId BecaId, Guid PeriodoAcademicoId, bool CumplePermanencia, decimal Promedio,
    bool HayConsecuenciaPendiente, Guid? ReporteId = null, Guid? EvaluacionId = null);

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

    public EvaluacionAcademicaVigente? Evaluacion { get; private init; }
    public decimal Minimo { get; private init; }
    public static DictamenDeRenovacion Evaluar(Beca beca, Renovacion renovacion,
        EvaluacionAcademicaVigente? evaluacion, decimal minimo)
    {
        var motivo = PoliticaDeRenovacion.Dictaminar(beca, renovacion, evaluacion, minimo);
        return new DictamenDeRenovacion(renovacion.Id, beca.PeriodoAcademicoId, renovacion.ReservaId, motivo) { Evaluacion = evaluacion, Minimo = minimo };
    }
}
