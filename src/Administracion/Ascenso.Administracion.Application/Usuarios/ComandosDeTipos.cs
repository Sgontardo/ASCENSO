using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Usuarios;
using MediatR;

namespace Ascenso.Administracion.Application.Usuarios;

// Comandos de la HU-76 (docs/ddd/area-7/07-agregado-tipo-de-usuario.md), todos de la Dirección.

/// <summary>Tipo nuevo con nombre único (FA-2).</summary>
public sealed record CrearTipoDeUsuario(string? Nombre, IReadOnlyList<string>? Permisos)
    : IRequest<Result<TipoDeUsuarioDto>>, IComando;

/// <summary>Cambio de permisos ya confirmado por la Dirección (pasos 3 a 5, CA-76.5).</summary>
public sealed record CambiarPermisosDeTipo(string Codigo, IReadOnlyList<string>? Permisos) : IRequest<Result>, IComando;

/// <summary>Eliminar un tipo sin usuarios activos (FA-3).</summary>
public sealed record EliminarTipoDeUsuario(string Codigo) : IRequest<Result>, IComando;

internal sealed class ManejadoresDeTipos :
    IRequestHandler<CrearTipoDeUsuario, Result<TipoDeUsuarioDto>>,
    IRequestHandler<CambiarPermisosDeTipo, Result>,
    IRequestHandler<EliminarTipoDeUsuario, Result>
{
    private readonly ITiposDeUsuarioRepository _tipos;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;

    public ManejadoresDeTipos(ITiposDeUsuarioRepository tipos, IUsuarioActual actual, IReloj reloj)
    {
        _tipos = tipos;
        _actual = actual;
        _reloj = reloj;
    }

    public async Task<Result<TipoDeUsuarioDto>> Handle(CrearTipoDeUsuario comando, CancellationToken ct)
    {
        if (!EsDireccion) return Error.AccesoDenegado;
        var tipo = TipoDeUsuario.Crear(comando.Nombre, comando.Permisos, _reloj.Ahora);
        if (tipo.EsFallo) return tipo.Error;
        if (await _tipos.ExisteAsync(tipo.Valor.Codigo, ct))
            return TiposDeUsuarioErrors.NombreEnUso;

        _tipos.Agregar(tipo.Valor);
        return ConsultasDeTipos.ADto(tipo.Valor, 0);
    }

    public async Task<Result> Handle(CambiarPermisosDeTipo comando, CancellationToken ct)
    {
        if (!EsDireccion) return Error.AccesoDenegado;
        if (TipoDeUsuario.RolesExternos.Contains(comando.Codigo)) return TiposDeUsuarioErrors.RolExternoNoEditable;
        if (await _tipos.ObtenerAsync(comando.Codigo, ct) is not { Eliminado: false } tipo)
            return UsuariosErrors.TipoNoEncontrado;
        return tipo.CambiarPermisos(comando.Permisos, _reloj.Ahora);
    }

    public async Task<Result> Handle(EliminarTipoDeUsuario comando, CancellationToken ct)
    {
        if (!EsDireccion) return Error.AccesoDenegado;
        if (TipoDeUsuario.RolesExternos.Contains(comando.Codigo)) return TiposDeUsuarioErrors.RolExternoNoEditable;
        if (await _tipos.ObtenerAsync(comando.Codigo, ct) is not { Eliminado: false } tipo)
            return UsuariosErrors.TipoNoEncontrado;
        if (tipo.EsBase) return TiposDeUsuarioErrors.TipoBaseNoSeElimina;
        var activos = await _tipos.BloquearYContarUsuariosActivosAsync(tipo.Codigo, ct);
        return tipo.Eliminar(activos, _reloj.Ahora);
    }

    private bool EsDireccion => _actual.Rol == TipoDeUsuario.Direccion;
}
