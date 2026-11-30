using Ascenso.Postulaciones.Domain.DobleBeneficio;
using Ascenso.Postulaciones.Domain.Postulantes;

namespace Ascenso.Postulaciones.Application.Abstracciones;

public sealed record ProgramaResumenDto(
    Guid Id,
    string Nombre,
    TipoCobertura Cobertura,
    bool PermiteAcumulacion,
    string Estado);

public sealed record CicloResumenDto(
    Guid Id,
    Guid ProgramaId,
    string PeriodoAcademico,
    Guid? PeriodoAcademicoId = null,
    bool Abierto = true);

public interface IHistorialDeBecas
{
    Task<IReadOnlyList<BecaExistente>> BecasPorIdentificacionAsync(
        Identificacion identificacion,
        CancellationToken cancellationToken = default);
}

public interface IProgramas
{
    Task<ProgramaResumenDto?> ObtenerProgramaAsync(
        Guid programaId,
        CancellationToken cancellationToken = default);
}

public interface ICiclosLectura
{
    Task<CicloResumenDto?> ObtenerCicloAsync(
        Guid cicloId,
        CancellationToken cancellationToken = default);
}

public interface IRegistroDeBitacora
{
    Task RegistrarBloqueoDobleBeneficioAsync(
        Guid postulanteId,
        string actor,
        Guid programaId,
        Guid cicloId,
        Guid becaCausanteId,
        ReglaDobleBeneficio regla,
        DateTimeOffset ocurridoEn,
        CancellationToken cancellationToken = default);
}
