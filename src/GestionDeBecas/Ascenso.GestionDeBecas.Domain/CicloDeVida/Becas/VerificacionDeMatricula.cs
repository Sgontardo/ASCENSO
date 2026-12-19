using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public sealed class VerificacionDeMatricula
{
    public Guid BecaId { get; }
    public Guid PeriodoId { get; }
    public PeriodoAcademico Periodo { get; }

    private VerificacionDeMatricula(Guid beca, Guid id, PeriodoAcademico periodo)
        => (BecaId, PeriodoId, Periodo) = (beca, id, periodo);

    public static Result<VerificacionDeMatricula> Crear(Guid beca, Guid id, PeriodoAcademico periodo, bool vigente)
    {
        if (!vigente || beca == Guid.Empty || id == Guid.Empty || periodo is null)
            return Error.Validacion("Se requiere matrícula vigente verificada.");
        return new VerificacionDeMatricula(beca, id, periodo);
    }
}
