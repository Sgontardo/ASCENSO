using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulantes;

namespace Ascenso.Postulaciones.Application.Abstracciones;

public interface IReloj
{
    DateTimeOffset AhoraUtc { get; }
}

public interface IUnidadDeTrabajo
{
    Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default);
}

public interface IContextoDeUsuario
{
    string? CuentaId { get; }
    bool CorreoVerificado { get; }
    bool EsPostulante { get; }
    bool EsCoordinador { get; }
    IReadOnlyCollection<Guid> ProgramasAutorizados { get; }
    IReadOnlyCollection<string> Roles => Array.Empty<string>();
    bool TieneSegundoFactor => false;
}

public sealed record UniversidadConvenioDto(Guid Id, string Nombre, string EstadoConvenio);
public sealed record CarreraElegibleDto(Guid Id, string Nombre);

public interface IConvenios
{
    Task<IReadOnlyList<UniversidadConvenioDto>> UniversidadesConConvenioVigenteAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CarreraElegibleDto>?> CarrerasElegiblesAsync(Guid universidadId, CancellationToken cancellationToken = default);
}

public interface ICalendarioAcademico
{
    Task<string> PeriodoActualAsync(CancellationToken cancellationToken = default);
}

public interface IRepositorioDePostulantes
{
    Task<Postulante?> ObtenerPorCuentaAsync(CuentaId cuentaId, CancellationToken cancellationToken = default);
    Task<Postulante?> ObtenerPorIdAsync(PostulanteId id, CancellationToken cancellationToken = default);
    Task<bool> ExisteIdentificacionAsync(Identificacion identificacion, PostulanteId? excluirId = null, CancellationToken cancellationToken = default);
    Task<bool> TienePostulacionEnviadaEnProgramasAsync(PostulanteId postulanteId, IReadOnlyCollection<Guid> programasIds, CancellationToken cancellationToken = default);
    Task AgregarAsync(Postulante postulante, CancellationToken cancellationToken = default);
    Task ActualizarAsync(Postulante postulante, CancellationToken cancellationToken = default);
}
