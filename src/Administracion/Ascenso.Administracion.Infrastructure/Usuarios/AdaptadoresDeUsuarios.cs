using Ascenso.Administracion.Application.Conflictos;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;
using Ascenso.Administracion.Domain.Usuarios;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Administracion.Infrastructure.Usuarios;

internal sealed class UsuariosRepository : IUsuariosRepository
{
    /// <summary>Llave del candado de las Direcciones (número fijo, único en la base del servicio).</summary>
    private const long LlaveDelCandadoDeDireccion = 75_075_075;

    private readonly AdministracionDbContext _db;

    public UsuariosRepository(AdministracionDbContext db) => _db = db;

    public Task<Usuario?> ObtenerAsync(UsuarioId id, CancellationToken ct = default) =>
        _db.Usuarios.SingleOrDefaultAsync(u => u.Id == id, ct);

    public Task<bool> ExisteCorreoAsync(Correo correo, CancellationToken ct = default) =>
        _db.Usuarios.AnyAsync(u => u.Correo == correo, ct);

    public void Agregar(Usuario usuario) => _db.Usuarios.Add(usuario);

    public async Task<int> BloquearYContarDireccionesActivasAsync(CancellationToken ct = default)
    {
        if (_db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("La última Dirección se verifica dentro de la transacción del caso de uso.");
        await _db.Database.ExecuteSqlRawAsync($"SELECT pg_advisory_xact_lock({LlaveDelCandadoDeDireccion})", ct);
        return await _db.Usuarios.CountAsync(u => u.Tipo == TipoDeUsuario.Direccion && u.Estado == EstadoDeUsuario.Activo, ct);
    }
}

internal sealed class LecturaDeUsuarios : ILecturaDeUsuarios
{
    private readonly AdministracionDbContext _db;

    public LecturaDeUsuarios(AdministracionDbContext db) => _db = db;

    public async Task<IReadOnlyList<UsuarioDto>> ListarAsync(EstadoDeUsuario? estado, string? tipo, CancellationToken ct = default)
    {
        var consulta = _db.Usuarios.AsNoTracking();
        if (estado is { } e) consulta = consulta.Where(u => u.Estado == e);
        if (!string.IsNullOrWhiteSpace(tipo)) consulta = consulta.Where(u => u.Tipo == tipo);
        var usuarios = await consulta.OrderBy(u => u.Nombre).ToListAsync(ct);
        return usuarios.Select(ADto).ToList();
    }

    public async Task<UsuarioDto?> ObtenerAsync(UsuarioId id, CancellationToken ct = default) =>
        await _db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct) is { } u ? ADto(u) : null;

    private static UsuarioDto ADto(Usuario u) => new(u.Id.Valor, u.Correo.Valor, u.Nombre, u.Clase, u.Tipo, u.Alcance.Tipo,
        u.Alcance.Programas, u.Institucion, u.Estado, u.CreadoEn, u.DesactivadoEn, u.MotivoDeDesactivacion);
}

/// <summary>Los cuatro tipos base. La HU-76 los guardará en la base para que la Dirección los edite.</summary>
internal sealed class CatalogoDeTiposBase : ICatalogoDeTipos
{
    public Task<TipoDeUsuario?> ObtenerAsync(string codigo, CancellationToken ct = default) =>
        Task.FromResult(TipoDeUsuario.Base.FirstOrDefault(t => string.Equals(t.Codigo, codigo, StringComparison.OrdinalIgnoreCase)));
}

/// <summary>
/// Directorio del personal para la HU-79 leído de los usuarios internos: un Coordinador o una Dirección activos.
/// Reemplaza al que no estaba disponible fuera de desarrollo.
/// </summary>
internal sealed class DirectorioDePersonalDesdeUsuarios : IDirectorioDePersonal
{
    private readonly AdministracionDbContext _db;

    public DirectorioDePersonalDesdeUsuarios(AdministracionDbContext db) => _db = db;

    public async Task<Result<RolDelPersonal?>> RolActivoAsync(UsuarioId usuario, CancellationToken ct = default)
    {
        var tipo = await _db.Usuarios.AsNoTracking()
            .Where(u => u.Id == usuario && u.Estado == EstadoDeUsuario.Activo)
            .Select(u => u.Tipo)
            .SingleOrDefaultAsync(ct);
        return Result.Exito<RolDelPersonal?>(tipo switch
        {
            TipoDeUsuario.Coordinador => RolDelPersonal.Coordinador,
            TipoDeUsuario.Direccion => RolDelPersonal.Direccion,
            _ => null
        });
    }
}
