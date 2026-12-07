using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Usuarios;
using FluentValidation;
using MediatR;

namespace Ascenso.Administracion.Application.Usuarios;

// Comandos de la HU-75 (docs/ddd/area-7/06-agregado-usuario.md). Todos son de la Dirección. No hay comando para
// borrar un usuario (CA-75.6).

/// <summary>Alta de un usuario interno o, con <c>Externo</c>, de un evaluador externo (CA-75.1, FA-2).</summary>
public sealed record CrearUsuarioInterno(
    string? Nombre, string? Correo, string? Tipo, TipoDeAlcance Alcance, IReadOnlyList<Guid>? Programas,
    bool Externo, string? Institucion) : IRequest<Result<UsuarioDto>>, IComando;

/// <summary>Cambio de tipo o alcance (FA-3).</summary>
public sealed record CambiarTipoYAlcanceDeUsuario(Guid UsuarioId, string? Tipo, TipoDeAlcance Alcance, IReadOnlyList<Guid>? Programas)
    : IRequest<Result>, IComando;

/// <summary>Desactivación con motivo (FA-4).</summary>
public sealed record DesactivarUsuario(Guid UsuarioId, string? Motivo) : IRequest<Result>, IComando;

/// <summary>Reactivación (FA-7). <c>Tipo</c> solo hace falta si el tipo del usuario fue eliminado (HU-76 FA-3).</summary>
public sealed record ReactivarUsuario(Guid UsuarioId, string? Tipo = null) : IRequest<Result>, IComando;

/// <summary>Restablecer el segundo factor de quien perdió su dispositivo (FA-6).</summary>
public sealed record RestablecerSegundoFactorDeUsuario(Guid UsuarioId) : IRequest<Result>, IComando;

internal sealed class ValidadorDeAlta : AbstractValidator<CrearUsuarioInterno>
{
    public ValidadorDeAlta()
    {
        RuleFor(c => c.Nombre).NotEmpty().WithMessage(UsuariosErrors.NombreRequerido.Descripcion)
            .MaximumLength(Usuario.LongitudMaximaDelNombre);
        RuleFor(c => c.Correo).NotEmpty().WithMessage(UsuariosErrors.CorreoInvalido.Descripcion);
        RuleFor(c => c.Tipo).NotEmpty().WithMessage(UsuariosErrors.TipoNoEncontrado.Descripcion);
        RuleFor(c => c.Alcance).IsInEnum();
    }
}

internal sealed class ValidadorDeDesactivacion : AbstractValidator<DesactivarUsuario>
{
    public ValidadorDeDesactivacion() =>
        RuleFor(c => c.Motivo).NotEmpty().WithMessage(UsuariosErrors.MotivoRequerido.Descripcion)
            .MaximumLength(Usuario.LongitudMaximaDelMotivo);
}

internal sealed class ManejadoresDeUsuarios :
    IRequestHandler<CrearUsuarioInterno, Result<UsuarioDto>>,
    IRequestHandler<CambiarTipoYAlcanceDeUsuario, Result>,
    IRequestHandler<DesactivarUsuario, Result>,
    IRequestHandler<ReactivarUsuario, Result>,
    IRequestHandler<RestablecerSegundoFactorDeUsuario, Result>
{
    private static readonly string[] RolesDePostulante = { "Postulante", "Becario" };

    private readonly IUsuariosRepository _usuarios;
    private readonly ICatalogoDeTipos _tipos;
    private readonly IProveedorDeIdentidad _identidad;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;

    public ManejadoresDeUsuarios(IUsuariosRepository usuarios, ICatalogoDeTipos tipos, IProveedorDeIdentidad identidad,
        IUsuarioActual actual, IReloj reloj)
    {
        _usuarios = usuarios;
        _tipos = tipos;
        _identidad = identidad;
        _actual = actual;
        _reloj = reloj;
    }

    public async Task<Result<UsuarioDto>> Handle(CrearUsuarioInterno comando, CancellationToken ct)
    {
        if (!EsDireccion) return Error.AccesoDenegado;

        var correo = Correo.Crear(comando.Correo);
        if (correo.EsFallo) return correo.Error;
        if (await _tipos.ObtenerParaAsignarAsync(comando.Tipo ?? string.Empty, ct) is not { } tipo)
            return UsuariosErrors.TipoNoEncontrado;
        var alcance = Alcance.Crear(comando.Alcance, comando.Programas);
        if (alcance.EsFallo) return alcance.Error;

        // CA-75.2: correo de otro usuario interno o de una cuenta de postulante/becario.
        if (await _usuarios.ExisteCorreoAsync(correo.Valor, ct))
            return UsuariosErrors.CorreoEnUso;
        var existente = await _identidad.BuscarPorCorreoAsync(correo.Valor, ct);
        if (existente.EsFallo) return existente.Error;
        if (existente.Valor is { } cuenta)
            return cuenta.Roles.Any(r => RolesDePostulante.Contains(r, StringComparer.OrdinalIgnoreCase))
                ? UsuariosErrors.CorreoDePostulante : UsuariosErrors.CorreoEnUso;

        // Validar en el dominio antes de crear nada afuera: con un id provisional se descartan tipo, alcance y nombre.
        var ahora = _reloj.Ahora;
        var prueba = Fabricar(comando, UsuarioId.Nuevo(), correo.Valor, tipo, alcance.Valor, ahora);
        if (prueba.EsFallo) return prueba.Error;

        var id = await _identidad.CrearCuentaEInvitarAsync(correo.Valor, comando.Nombre!.Trim(), tipo.RolDelRealm, ct);
        if (id.EsFallo) return id.Error;

        var usuario = Fabricar(comando, id.Valor, correo.Valor, tipo, alcance.Valor, ahora).Valor;
        _usuarios.Agregar(usuario);
        return ConsultasDeUsuarios.ADto(usuario);
    }

    public async Task<Result> Handle(CambiarTipoYAlcanceDeUsuario comando, CancellationToken ct)
    {
        if (!EsDireccion) return Error.AccesoDenegado;
        if (await _usuarios.ObtenerAsync(new UsuarioId(comando.UsuarioId), ct) is not { } usuario)
            return UsuariosErrors.UsuarioNoEncontrado;
        if (await _tipos.ObtenerParaAsignarAsync(comando.Tipo ?? string.Empty, ct) is not { } tipo)
            return UsuariosErrors.TipoNoEncontrado;
        var alcance = Alcance.Crear(comando.Alcance, comando.Programas);
        if (alcance.EsFallo) return alcance.Error;

        var tipoAnterior = usuario.Tipo;
        if (usuario.EsDireccionActiva && !tipo.EsDireccion && await EsUltimaDireccion(ct))
            return UsuariosErrors.UltimaDireccion;

        var cambio = usuario.CambiarTipoYAlcance(tipo, alcance.Valor, _reloj.Ahora);
        if (cambio.EsFallo) return cambio;
        return await CambiarRolSiHaceFalta(usuario.Id, tipoAnterior, tipo, ct);
    }

    public async Task<Result> Handle(DesactivarUsuario comando, CancellationToken ct)
    {
        if (!EsDireccion) return Error.AccesoDenegado;
        if (await _usuarios.ObtenerAsync(new UsuarioId(comando.UsuarioId), ct) is not { } usuario)
            return UsuariosErrors.UsuarioNoEncontrado;
        if (usuario.EsDireccionActiva && await EsUltimaDireccion(ct))
            return UsuariosErrors.UltimaDireccion;

        var desactivacion = usuario.Desactivar(comando.Motivo, _reloj.Ahora);
        if (desactivacion.EsFallo) return desactivacion;
        return await _identidad.DeshabilitarAsync(usuario.Id, ct); // cierra sus sesiones
    }

    public async Task<Result> Handle(ReactivarUsuario comando, CancellationToken ct)
    {
        if (!EsDireccion) return Error.AccesoDenegado;
        if (await _usuarios.ObtenerAsync(new UsuarioId(comando.UsuarioId), ct) is not { } usuario)
            return UsuariosErrors.UsuarioNoEncontrado;

        if (usuario.Estado == EstadoDeUsuario.Activo) return UsuariosErrors.YaActivo;

        // Su tipo pudo eliminarse mientras estaba desactivado: entonces la Dirección indica otro (HU-76 FA-3).
        var codigo = string.IsNullOrWhiteSpace(comando.Tipo) ? usuario.Tipo : comando.Tipo;
        if (await _tipos.ObtenerParaAsignarAsync(codigo, ct) is not { } tipo)
            return string.IsNullOrWhiteSpace(comando.Tipo) ? UsuariosErrors.TipoEliminadoAlReactivar : UsuariosErrors.TipoNoEncontrado;

        var tipoAnterior = usuario.Tipo;
        var reactivacion = usuario.Reactivar(_reloj.Ahora, tipo);
        if (reactivacion.EsFallo) return reactivacion;
        var rol = await CambiarRolSiHaceFalta(usuario.Id, tipoAnterior, tipo, ct);
        if (rol.EsFallo) return rol;
        return await _identidad.HabilitarAsync(usuario.Id, ct);
    }

    public async Task<Result> Handle(RestablecerSegundoFactorDeUsuario comando, CancellationToken ct)
    {
        if (!EsDireccion) return Error.AccesoDenegado;
        if (await _usuarios.ObtenerAsync(new UsuarioId(comando.UsuarioId), ct) is not { } usuario)
            return UsuariosErrors.UsuarioNoEncontrado;

        var restablecer = usuario.RestablecerSegundoFactor(_reloj.Ahora);
        if (restablecer.EsFallo) return restablecer;
        return await _identidad.RestablecerSegundoFactorAsync(usuario.Id, ct);
    }

    private bool EsDireccion => _actual.Rol == TipoDeUsuario.Direccion;

    /// <summary>Los tipos creados por la Dirección comparten el rol <c>PersonalInterno</c>: entre ellos no cambia el rol.</summary>
    private async Task<Result> CambiarRolSiHaceFalta(UsuarioId id, string tipoAnterior, TipoDeUsuario nuevo, CancellationToken ct)
    {
        var rolAnterior = TipoDeUsuario.RolDelRealmPara(tipoAnterior);
        return rolAnterior == nuevo.RolDelRealm ? Result.Exito() : await _identidad.CambiarRolAsync(id, rolAnterior, nuevo.RolDelRealm, ct);
    }

    private async Task<bool> EsUltimaDireccion(CancellationToken ct) =>
        await _usuarios.BloquearYContarDireccionesActivasAsync(ct) <= 1;

    private static Result<Usuario> Fabricar(
        CrearUsuarioInterno comando, UsuarioId id, Correo correo, TipoDeUsuario tipo, Alcance alcance, DateTimeOffset ahora) =>
        comando.Externo
            ? Usuario.CrearEvaluadorExterno(id, correo, comando.Nombre, comando.Institucion, tipo, alcance, ahora)
            : Usuario.CrearInterno(id, correo, comando.Nombre, tipo, alcance, ahora);
}
