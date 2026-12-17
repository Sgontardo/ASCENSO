using Ascenso.Administracion.Application.Conflictos;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;
using Ascenso.Administracion.Domain.Cuentas;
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

    public async Task<ContactoDelUsuarioDto?> ObtenerContactoAsync(UsuarioId id, CancellationToken ct = default)
    {
        if (await _db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct) is { } u)
            return new ContactoDelUsuarioDto(u.Id.Valor, u.Nombre, u.Correo.Valor, u.Estado == EstadoDeUsuario.Activo, u.Tipo);

        return await _db.Cuentas.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct) is { } c
            ? new ContactoDelUsuarioDto(c.Id.Valor, c.Nombre, c.Correo.Valor, c.Estado == EstadoDeCuenta.Activa, Cuenta.RolPostulante)
            : null;
    }

    private static UsuarioDto ADto(Usuario u) => new(u.Id.Valor, u.Correo.Valor, u.Nombre, u.Clase, u.Tipo, u.Alcance.Tipo,
        u.Alcance.Programas, u.Institucion, u.Estado, u.CreadoEn, u.DesactivadoEn, u.MotivoDeDesactivacion);
}

/// <summary>
/// Candado del catálogo de tipos (número fijo, único en la base del servicio): compartido para asignar un tipo,
/// exclusivo para eliminarlo (CA-76.3).
/// </summary>
internal static class CandadoDeTipos
{
    public const long Llave = 76_076_076;

    public static async Task TomarAsync(AdministracionDbContext db, bool exclusivo, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("El catálogo de tipos se bloquea dentro de la transacción del caso de uso.");
        var funcion = exclusivo ? "pg_advisory_xact_lock" : "pg_advisory_xact_lock_shared";
        await db.Database.ExecuteSqlRawAsync($"SELECT {funcion}({Llave})", ct);
    }
}

/// <summary>Tipos vigentes guardados en la base (HU-76): la Dirección los edita y rigen desde la siguiente operación.</summary>
internal sealed class CatalogoDeTiposEnBase : ICatalogoDeTipos
{
    private readonly AdministracionDbContext _db;

    public CatalogoDeTiposEnBase(AdministracionDbContext db) => _db = db;

    public Task<TipoDeUsuario?> ObtenerVigenteAsync(string codigo, CancellationToken ct = default) =>
        _db.TiposDeUsuario.AsNoTracking().SingleOrDefaultAsync(t => t.Codigo == codigo && !t.Eliminado, ct);

    public async Task<TipoDeUsuario?> ObtenerParaAsignarAsync(string codigo, CancellationToken ct = default)
    {
        await CandadoDeTipos.TomarAsync(_db, exclusivo: false, ct);
        return await ObtenerVigenteAsync(codigo, ct);
    }
}

internal sealed class TiposDeUsuarioRepository : ITiposDeUsuarioRepository
{
    private readonly AdministracionDbContext _db;

    public TiposDeUsuarioRepository(AdministracionDbContext db) => _db = db;

    public Task<TipoDeUsuario?> ObtenerAsync(string codigo, CancellationToken ct = default) =>
        _db.TiposDeUsuario.SingleOrDefaultAsync(t => t.Codigo == codigo, ct);

    public Task<bool> ExisteAsync(string codigo, CancellationToken ct = default) =>
        _db.TiposDeUsuario.AnyAsync(t => t.Codigo.ToLower() == codigo.ToLower(), ct);

    public void Agregar(TipoDeUsuario tipo) => _db.TiposDeUsuario.Add(tipo);

    public async Task<int> BloquearYContarUsuariosActivosAsync(string codigo, CancellationToken ct = default)
    {
        await CandadoDeTipos.TomarAsync(_db, exclusivo: true, ct);
        return await _db.Usuarios.CountAsync(u => u.Tipo == codigo && u.Estado == EstadoDeUsuario.Activo, ct);
    }
}

internal sealed class LecturaDeTipos : ILecturaDeTipos
{
    private readonly AdministracionDbContext _db;

    public LecturaDeTipos(AdministracionDbContext db) => _db = db;

    public async Task<IReadOnlyList<TipoDeUsuarioDto>> ListarAsync(CancellationToken ct = default)
    {
        var tipos = await _db.TiposDeUsuario.AsNoTracking().Where(t => !t.Eliminado).ToListAsync(ct);
        var activos = await _db.Usuarios.AsNoTracking()
            .Where(u => u.Estado == EstadoDeUsuario.Activo)
            .GroupBy(u => u.Tipo)
            .Select(g => new { Tipo = g.Key, Cuantos = g.Count() })
            .ToDictionaryAsync(g => g.Tipo, g => g.Cuantos, ct);
        return tipos.OrderByDescending(t => t.EsBase).ThenBy(t => t.Nombre)
            .Select(t => ADto(t, activos.GetValueOrDefault(t.Codigo))).ToList();
    }

    public async Task<TipoDeUsuarioDto?> ObtenerAsync(string codigo, CancellationToken ct = default) =>
        await _db.TiposDeUsuario.AsNoTracking().SingleOrDefaultAsync(t => t.Codigo == codigo && !t.Eliminado, ct) is { } tipo
            ? ADto(tipo, await ContarUsuariosActivosAsync(codigo, ct))
            : null;

    public Task<int> ContarUsuariosActivosAsync(string codigo, CancellationToken ct = default) =>
        _db.Usuarios.CountAsync(u => u.Tipo == codigo && u.Estado == EstadoDeUsuario.Activo, ct);

    private static TipoDeUsuarioDto ADto(TipoDeUsuario t, int activos) => new(
        t.Codigo, t.Nombre, t.EsBase, t.RequiereSegundoFactor, t.Permisos.Order(StringComparer.Ordinal).ToList(), activos);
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
