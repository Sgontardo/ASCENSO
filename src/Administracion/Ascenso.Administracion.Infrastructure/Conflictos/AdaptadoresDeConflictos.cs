using Ascenso.Administracion.Application.Conflictos;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Administracion.Infrastructure.Conflictos;

internal sealed class ConflictosDeInteresRepository : IConflictosDeInteresRepository
{
    private readonly AdministracionDbContext _db;

    public ConflictosDeInteresRepository(AdministracionDbContext db) => _db = db;

    public Task<bool> ExisteAsync(UsuarioId declarante, PersonaId postulante, CancellationToken ct = default) =>
        _db.ConflictosDeInteres.AnyAsync(c => c.DeclaranteId == declarante && c.PostulanteId == postulante, ct);

    public void Agregar(ConflictoDeInteres conflicto) => _db.ConflictosDeInteres.Add(conflicto);
}

internal sealed class ResponsablesAlternosRepository : IResponsablesAlternosRepository
{
    private readonly AdministracionDbContext _db;

    public ResponsablesAlternosRepository(AdministracionDbContext db) => _db = db;

    public Task<ResponsableAlterno?> ObtenerAsync(ResponsableAlternoId id, CancellationToken ct = default) =>
        _db.ResponsablesAlternos.SingleOrDefaultAsync(r => r.Id == id, ct);

    public void Agregar(ResponsableAlterno reasignacion) => _db.ResponsablesAlternos.Add(reasignacion);
}

internal sealed class LecturaDeConflictos : ILecturaDeConflictos
{
    private readonly AdministracionDbContext _db;

    public LecturaDeConflictos(AdministracionDbContext db) => _db = db;

    public Task<bool> TieneConflictoAsync(UsuarioId declarante, PersonaId postulante, CancellationToken ct = default) =>
        _db.ConflictosDeInteres.AsNoTracking().AnyAsync(c => c.DeclaranteId == declarante && c.PostulanteId == postulante, ct);

    public async Task<IReadOnlyList<ConflictoDto>> DeclaradosPorAsync(UsuarioId declarante, CancellationToken ct = default)
    {
        var conflictos = await _db.ConflictosDeInteres.AsNoTracking()
            .Where(c => c.DeclaranteId == declarante)
            .OrderByDescending(c => c.DeclaradoEn)
            .ToListAsync(ct);
        return conflictos.Select(c => new ConflictoDto(c.Id.Valor, c.PostulanteId.Valor, c.Causa, c.Explicacion,
            c.RolDelDeclarante, c.DeclaradoEn, c.OrigenId)).ToList();
    }

    public async Task<IReadOnlyList<ResponsableAlternoDto>> ReasignacionesAsync(
        EstadoDeReasignacion? estado, CancellationToken ct = default)
    {
        var consulta = _db.ResponsablesAlternos.AsNoTracking();
        if (estado is { } e) consulta = consulta.Where(r => r.Estado == e);
        var reasignaciones = await consulta.OrderBy(r => r.CreadoEn).ToListAsync(ct);
        return reasignaciones.Select(r => new ResponsableAlternoDto(r.Id.Valor, r.ConflictoId.Valor, r.PostulanteId.Valor,
            r.ResponsableOriginalId.Valor, r.RolDelOriginal, r.AlternoId?.Valor, r.Estado, r.CreadoEn, r.AsignadoEn)).ToList();
    }
}

/// <summary>
/// Solo Development: directorio del personal leído de <c>DirectorioDePersonalSimulado:Usuarios</c>, con pares
/// <c>UsuarioId</c>/<c>Rol</c> (Coordinador o Direccion). Lo reemplazará la lectura de Keycloak (HU-75).
/// </summary>
internal sealed class DirectorioDePersonalSimulado : IDirectorioDePersonal
{
    public const string ClaveUsar = "DirectorioDePersonal:UsarSimulado";
    public const string SeccionUsuarios = "DirectorioDePersonalSimulado:Usuarios";

    private readonly IReadOnlyDictionary<UsuarioId, RolDelPersonal> _usuarios;

    public DirectorioDePersonalSimulado(IConfiguration configuracion) =>
        _usuarios = configuracion.GetSection(SeccionUsuarios).GetChildren()
            .ToDictionary(u => new UsuarioId(Guid.Parse(u["UsuarioId"]!)), u => Enum.Parse<RolDelPersonal>(u["Rol"]!));

    public Task<Result<RolDelPersonal?>> RolActivoAsync(UsuarioId usuario, CancellationToken ct = default) =>
        Task.FromResult(Result.Exito<RolDelPersonal?>(_usuarios.TryGetValue(usuario, out var rol) ? rol : null));
}

/// <summary>
/// Fuera de desarrollo, mientras la gestión de usuarios (HU-75) no lea Keycloak, no se puede verificar al alterno:
/// la asignación responde 503 y la reasignación sigue pendiente (fallo cerrado).
/// </summary>
internal sealed class DirectorioDePersonalNoDisponible : IDirectorioDePersonal
{
    public Task<Result<RolDelPersonal?>> RolActivoAsync(UsuarioId usuario, CancellationToken ct = default) =>
        Task.FromResult(Result.Fallo<RolDelPersonal?>(ErroresDeIntegracionDeConflictos.DirectorioNoDisponible));
}
