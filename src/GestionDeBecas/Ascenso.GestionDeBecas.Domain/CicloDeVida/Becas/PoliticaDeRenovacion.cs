using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public static class PoliticaDeRenovacion
{
    public static MotivoDeDictamen Dictaminar(Beca beca, Renovacion renovacion, EvaluacionAcademicaVigente? evaluacion, decimal minimo)
    {
        return evaluacion switch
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
    }
}
