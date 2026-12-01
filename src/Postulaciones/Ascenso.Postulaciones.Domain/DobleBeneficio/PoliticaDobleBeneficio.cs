namespace Ascenso.Postulaciones.Domain.DobleBeneficio;

public enum TipoCobertura
{
    Parcial = 1,
    Completa = 2
}

public enum EstadoBeca
{
    Otorgada = 1,
    Activa = 2,
    Suspendida = 3,
    Renovada = 4,
    Concluida = 5,
    Revocada = 6
}

public enum ReglaDobleBeneficio
{
    A = 1,
    B = 2
}

public sealed record BecaExistente(
    Guid BecaId,
    Guid ProgramaId,
    string NombrePrograma,
    string PeriodoAcademico,
    TipoCobertura Cobertura,
    EstadoBeca Estado,
    Guid? PeriodoAcademicoId = null);

public sealed record DestinoDePostulacion(
    Guid ProgramaId,
    string PeriodoAcademico,
    TipoCobertura Cobertura,
    bool PermiteAcumulacion,
    Guid? PeriodoAcademicoId = null);

public sealed record ResultadoDobleBeneficio(
    bool Permitido,
    bool ConAcumulacion,
    Guid? BecaCausanteId,
    ReglaDobleBeneficio? ReglaBloqueo,
    string? MensajeBloqueo,
    string? PeriodoBecaCausante = null,
    string? ProgramaBecaCausante = null)
{
    public static ResultadoDobleBeneficio Permitir() =>
        new(true, false, null, null, null);

    public static ResultadoDobleBeneficio PermitirConAcumulacion(Guid becaId) =>
        new(true, true, becaId, null, null);

    public static ResultadoDobleBeneficio BloquearPorReglaB(BecaExistente beca) =>
        new(
            false,
            false,
            beca.BecaId,
            ReglaDobleBeneficio.B,
            "No se pueden tener dos becas de cobertura completa vigentes.",
            beca.PeriodoAcademico,
            beca.NombrePrograma);

    public static ResultadoDobleBeneficio BloquearPorReglaA(BecaExistente beca) =>
        new(
            false,
            false,
            beca.BecaId,
            ReglaDobleBeneficio.A,
            $"Ya tienes una beca vigente en el periodo {beca.PeriodoAcademico} en el programa {beca.NombrePrograma}; este programa no permite acumulación.",
            beca.PeriodoAcademico,
            beca.NombrePrograma);
}

public static class PoliticaDobleBeneficio
{
    public static bool EsVigente(EstadoBeca estado) =>
        estado is EstadoBeca.Otorgada or EstadoBeca.Activa or EstadoBeca.Suspendida or EstadoBeca.Renovada;

    public static ResultadoDobleBeneficio Evaluar(
        IReadOnlyCollection<BecaExistente> becas,
        DestinoDePostulacion destino)
    {
        var vigentes = becas.Where(b => EsVigente(b.Estado)).ToList();
        if (vigentes.Count == 0)
            return ResultadoDobleBeneficio.Permitir();

        // Regla B primero (cualquier período, RD-106 / RD-108)
        if (destino.Cobertura == TipoCobertura.Completa)
        {
            var completaVigente = vigentes.FirstOrDefault(b => b.Cobertura == TipoCobertura.Completa);
            if (completaVigente is not null)
                return ResultadoDobleBeneficio.BloquearPorReglaB(completaVigente);
        }

        // Regla A (mismo período)
        var mismoPeriodo = vigentes.FirstOrDefault(b =>
            b.PeriodoAcademicoId is Guid periodoBeca && destino.PeriodoAcademicoId is Guid periodoDestino
                ? periodoBeca == periodoDestino
                : string.Equals(b.PeriodoAcademico, destino.PeriodoAcademico, StringComparison.OrdinalIgnoreCase));

        if (mismoPeriodo is null)
            return ResultadoDobleBeneficio.Permitir();

        if (!destino.PermiteAcumulacion)
            return ResultadoDobleBeneficio.BloquearPorReglaA(mismoPeriodo with { PeriodoAcademico = destino.PeriodoAcademico });

        return ResultadoDobleBeneficio.PermitirConAcumulacion(mismoPeriodo.BecaId);
    }
}
