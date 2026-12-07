using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Usuarios;
using MediatR;

namespace Ascenso.Administracion.Application.Usuarios;

public sealed record ListarUsuarios(EstadoDeUsuario? Estado, string? Tipo) : IRequest<Result<IReadOnlyList<UsuarioDto>>>, IConsulta;

public sealed record ObtenerUsuario(Guid UsuarioId) : IRequest<Result<UsuarioDto>>, IConsulta;

/// <summary>Servicio interno para la autorización (HU-77) y los demás servicios: lo que el usuario puede hacer ahora.</summary>
public sealed record ConsultarPermisosDeUsuario(Guid UsuarioId) : IRequest<Result<PermisosDelUsuarioDto>>, IConsulta;

/// <summary>Servicio interno para Comunicaciones: nombre y correo del usuario.</summary>
public sealed record ConsultarContactoDeUsuario(Guid UsuarioId) : IRequest<Result<ContactoDelUsuarioDto>>, IConsulta;

internal sealed class ConsultasDeUsuarios :
    IRequestHandler<ListarUsuarios, Result<IReadOnlyList<UsuarioDto>>>,
    IRequestHandler<ObtenerUsuario, Result<UsuarioDto>>,
    IRequestHandler<ConsultarPermisosDeUsuario, Result<PermisosDelUsuarioDto>>,
    IRequestHandler<ConsultarContactoDeUsuario, Result<ContactoDelUsuarioDto>>
{
    private readonly ILecturaDeUsuarios _lectura;
    private readonly ICatalogoDeTipos _tipos;
    private readonly IUsuarioActual _actual;

    public ConsultasDeUsuarios(ILecturaDeUsuarios lectura, ICatalogoDeTipos tipos, IUsuarioActual actual)
    {
        _lectura = lectura;
        _tipos = tipos;
        _actual = actual;
    }

    public async Task<Result<IReadOnlyList<UsuarioDto>>> Handle(ListarUsuarios consulta, CancellationToken ct)
    {
        if (_actual.Rol != TipoDeUsuario.Direccion) return Error.AccesoDenegado;
        return Result.Exito(await _lectura.ListarAsync(consulta.Estado, consulta.Tipo, ct));
    }

    public async Task<Result<UsuarioDto>> Handle(ObtenerUsuario consulta, CancellationToken ct)
    {
        if (_actual.Rol != TipoDeUsuario.Direccion) return Error.AccesoDenegado;
        return await _lectura.ObtenerAsync(new UsuarioId(consulta.UsuarioId), ct) is { } usuario
            ? usuario : UsuariosErrors.UsuarioNoEncontrado;
    }

    public async Task<Result<PermisosDelUsuarioDto>> Handle(ConsultarPermisosDeUsuario consulta, CancellationToken ct)
    {
        if (await _lectura.ObtenerAsync(new UsuarioId(consulta.UsuarioId), ct) is not { } usuario)
            return UsuariosErrors.UsuarioNoEncontrado;
        var activo = usuario.Estado == EstadoDeUsuario.Activo;
        var permisos = activo && await _tipos.ObtenerVigenteAsync(usuario.Tipo, ct) is { } tipo
            ? tipo.Permisos.Order().ToList() : new List<string>();
        return new PermisosDelUsuarioDto(usuario.Id, activo, usuario.Clase, usuario.Tipo, permisos, usuario.Alcance, usuario.Programas);
    }

    public async Task<Result<ContactoDelUsuarioDto>> Handle(ConsultarContactoDeUsuario consulta, CancellationToken ct) =>
        await _lectura.ObtenerAsync(new UsuarioId(consulta.UsuarioId), ct) is { } u
            ? new ContactoDelUsuarioDto(u.Id, u.Nombre, u.Correo, u.Estado == EstadoDeUsuario.Activo, u.Tipo)
            : UsuariosErrors.UsuarioNoEncontrado;

    internal static UsuarioDto ADto(Usuario u) => new(u.Id.Valor, u.Correo.Valor, u.Nombre, u.Clase, u.Tipo, u.Alcance.Tipo,
        u.Alcance.Programas, u.Institucion, u.Estado, u.CreadoEn, u.DesactivadoEn, u.MotivoDeDesactivacion);
}
