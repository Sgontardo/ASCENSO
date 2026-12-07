using Ascenso.Administracion.Application.Autorizacion;
using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Usuarios;
using MediatR;

namespace Ascenso.Administracion.Application.Usuarios;

[RequierePermiso(Domain.Usuarios.Permisos.GestionarTiposDeUsuario)]
public sealed record ListarTiposDeUsuario : IRequest<Result<IReadOnlyList<TipoDeUsuarioDto>>>, IConsulta;

[RequierePermiso(Domain.Usuarios.Permisos.GestionarTiposDeUsuario)]
public sealed record ObtenerTipoDeUsuario(string Codigo) : IRequest<Result<TipoDeUsuarioDto>>, IConsulta;

/// <summary>La lista fija de operaciones y los pares que no pueden ir juntos.</summary>
[RequierePermiso(Domain.Usuarios.Permisos.GestionarTiposDeUsuario)]
public sealed record ConsultarCatalogoDePermisos : IRequest<Result<CatalogoDePermisosDto>>, IConsulta;

/// <summary>
/// Antes de confirmar: cuántos usuarios activos se verán afectados y qué cambia (paso 4, CA-76.5). Rechaza lo mismo
/// que rechazaría el cambio (choques, permisos protegidos de la Dirección).
/// </summary>
[RequierePermiso(Domain.Usuarios.Permisos.GestionarTiposDeUsuario)]
public sealed record PrevisualizarCambioDePermisos(string Codigo, IReadOnlyList<string>? Permisos)
    : IRequest<Result<VistaPreviaDePermisosDto>>, IConsulta;

internal sealed class ConsultasDeTipos :
    IRequestHandler<ListarTiposDeUsuario, Result<IReadOnlyList<TipoDeUsuarioDto>>>,
    IRequestHandler<ObtenerTipoDeUsuario, Result<TipoDeUsuarioDto>>,
    IRequestHandler<ConsultarCatalogoDePermisos, Result<CatalogoDePermisosDto>>,
    IRequestHandler<PrevisualizarCambioDePermisos, Result<VistaPreviaDePermisosDto>>
{
    private readonly ILecturaDeTipos _lectura;
    private readonly ICatalogoDeTipos _catalogo;

    public ConsultasDeTipos(ILecturaDeTipos lectura, ICatalogoDeTipos catalogo)
    {
        _lectura = lectura;
        _catalogo = catalogo;
    }

    public async Task<Result<IReadOnlyList<TipoDeUsuarioDto>>> Handle(ListarTiposDeUsuario consulta, CancellationToken ct)
    {
        return Result.Exito(await _lectura.ListarAsync(ct));
    }

    public async Task<Result<TipoDeUsuarioDto>> Handle(ObtenerTipoDeUsuario consulta, CancellationToken ct)
    {
        if (TipoDeUsuario.RolesExternos.Contains(consulta.Codigo)) return TiposDeUsuarioErrors.RolExternoNoEditable;
        return await _lectura.ObtenerAsync(consulta.Codigo, ct) is { } tipo ? tipo : UsuariosErrors.TipoNoEncontrado;
    }

    public Task<Result<CatalogoDePermisosDto>> Handle(ConsultarCatalogoDePermisos consulta, CancellationToken ct)
    {
        var catalogo = new CatalogoDePermisosDto(
            Permisos.Todos.Order(StringComparer.Ordinal).ToList(),
            CatalogoDeIncompatibilidades.Pares.Select(p => new ParIncompatibleDto(p.A, p.B)).ToList());
        return Task.FromResult(Result.Exito(catalogo));
    }

    public async Task<Result<VistaPreviaDePermisosDto>> Handle(PrevisualizarCambioDePermisos consulta, CancellationToken ct)
    {
        if (TipoDeUsuario.RolesExternos.Contains(consulta.Codigo)) return TiposDeUsuarioErrors.RolExternoNoEditable;
        if (await _catalogo.ObtenerVigenteAsync(consulta.Codigo, ct) is not { } tipo)
            return UsuariosErrors.TipoNoEncontrado;
        var nuevos = tipo.ValidarPermisos(consulta.Permisos);
        if (nuevos.EsFallo) return nuevos.Error;

        var actuales = tipo.Permisos;
        return new VistaPreviaDePermisosDto(
            tipo.Codigo,
            await _lectura.ContarUsuariosActivosAsync(tipo.Codigo, ct),
            nuevos.Valor.Except(actuales).Order(StringComparer.Ordinal).ToList(),
            actuales.Except(nuevos.Valor).Order(StringComparer.Ordinal).ToList());
    }

    internal static TipoDeUsuarioDto ADto(TipoDeUsuario t, int usuariosActivos) => new(
        t.Codigo, t.Nombre, t.EsBase, t.RequiereSegundoFactor, t.Permisos.Order(StringComparer.Ordinal).ToList(), usuariosActivos);
}
