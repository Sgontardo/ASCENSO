using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.Revisiones;

namespace Ascenso.Desembolsos.Application.Revisiones;

public interface IRevisionDeSuspensionRepository
{
    Task<RevisionDeSuspension?> ObtenerAsync(Guid suspensionId, CancellationToken ct);
    Task<IReadOnlyList<RevisionDeSuspension>> VigentesPorBecaAsync(Guid becaId, CancellationToken ct);
    void Agregar(RevisionDeSuspension revision);
    Task<bool> BecaFinalizadaAsync(Guid becaId, CancellationToken ct);
    Task BloquearBecaAsync(Guid becaId, CancellationToken ct);
    Task<AplicarFechaDeRevisionModificada?> PosposicionAsync(Guid suspensionId, CancellationToken ct);
    void Conservar(AplicarFechaDeRevisionModificada evento);
    void RetirarPosposicion(Guid suspensionId);
    Task<long> VersionDeCierreAsync(Guid becaId, CancellationToken ct);
    void ConservarCierre(Guid becaId, long version);
}

public interface IRevisionesDeSuspensionQueries
{
    Task<IReadOnlyList<Guid>> CandidatasParaAviso(DateOnly hoy, PoliticaDeAvisos politica, CancellationToken ct);
    Task<IReadOnlyList<AlertaDeRevisionDto>> AlertasVigentes(IReadOnlyCollection<Guid> programas, CancellationToken ct);
    Task<IReadOnlyList<AlertaDeRevisionDto>> AlertasVigentesTodas(CancellationToken ct) => AlertasVigentes([], ct);
}

public interface IAlertasDeRevisionRepository
{
    void Agregar(AlertaDeRevisionDto alerta);
}

public interface IContextoDeBecaPort
{
    Task<Result<ContextoDeBeca>> Obtener(Guid becaId, Guid programaId, CancellationToken ct);
}

public sealed record ContextoDeBeca(Guid CoordinadorId, string NombreDelBecario, string NombreDelPrograma);

public sealed record AlertaDeRevisionDto(Guid SuspensionId, Guid BecaId, Guid ProgramaId, Guid CoordinadorId,
    string NombreDelBecario, string NombreDelPrograma, string Motivo, int DiasSuspendida, int NumeroDeAviso,
    DateOnly FechaDeRevision, string Enlace, string? AccionEsperada, DateTimeOffset GeneradaEn);

public sealed class ActorDelSistema : IUsuarioActual
{
    public UsuarioId UsuarioId => default;
    public string Rol => "Sistema";
    public BecarioId? BecarioId => null;
    public string Identificacion => "Sistema";
    public bool Tiene2FA => false;
    public bool TieneRol(string rol) => rol == Rol;
}
