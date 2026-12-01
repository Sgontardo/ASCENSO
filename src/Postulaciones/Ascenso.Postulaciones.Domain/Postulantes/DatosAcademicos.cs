using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Postulantes;

public enum CondicionAcademica
{
    Matriculado = 1,
    Admitido = 2
}

public sealed record DatosAcademicos
{
    public UniversidadId UniversidadId { get; }
    public CarreraId CarreraId { get; }
    public string PeriodoAcademico { get; }
    public CondicionAcademica CondicionAcademica { get; }

    private DatosAcademicos(
        UniversidadId universidadId,
        CarreraId carreraId,
        string periodoAcademico,
        CondicionAcademica condicionAcademica)
    {
        UniversidadId = universidadId;
        CarreraId = carreraId;
        PeriodoAcademico = periodoAcademico;
        CondicionAcademica = condicionAcademica;
    }

    public static Result<DatosAcademicos> Crear(
        UniversidadId universidadId,
        CarreraId carreraId,
        string? periodoAcademico,
        CondicionAcademica condicionAcademica)
    {
        if (universidadId.Valor == Guid.Empty)
            return PostulanteErrors.UniversidadRequerida;

        if (carreraId.Valor == Guid.Empty)
            return PostulanteErrors.CarreraRequerida;

        if (string.IsNullOrWhiteSpace(periodoAcademico))
            return PostulanteErrors.PeriodoAcademicoRequerido;

        if (!Enum.IsDefined(condicionAcademica))
            return PostulanteErrors.CondicionAcademicaInvalida;

        return new DatosAcademicos(universidadId, carreraId, periodoAcademico.Trim(), condicionAcademica);
    }

    internal static DatosAcademicos Restaurar(
        UniversidadId universidadId,
        CarreraId carreraId,
        string periodoAcademico,
        CondicionAcademica condicionAcademica) =>
        new(universidadId, carreraId, periodoAcademico, condicionAcademica);
}
