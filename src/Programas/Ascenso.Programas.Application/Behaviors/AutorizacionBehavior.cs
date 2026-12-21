using System.Collections.Concurrent;
using System.Reflection;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Domain.Programas;
using MediatR;

namespace Ascenso.Programas.Application.Behaviors;

/// <summary>
/// Decorador AOP (primer eslabón del pipeline): exige el tipo de usuario y la verificación en dos pasos
/// que declara el request con <see cref="RequiereTipoDeUsuarioAttribute"/> (RN-12, CA-26.6, CA-27.6) y,
/// para personal interno, los permisos D-A7-08 declarados con <see cref="RequierePermisoAttribute"/>.
/// Un request sin atributo se rechaza (seguro por defecto). La autorización se consulta en cada operación
/// (I-T4) y un fallo responde fail-closed 503 (<c>Integracion.AutorizacionNoDisponible</c>).
/// </summary>
public sealed class AutorizacionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly ConcurrentDictionary<Type, (RequiereTipoDeUsuarioAttribute? Requisito, string[] Permisos)> Cache = new();

    private readonly IUsuarioActual _actual;
    private readonly IAutorizacion? _autorizacion;

    public AutorizacionBehavior(IUsuarioActual actual, IAutorizacion? autorizacion = null)
    {
        _actual = actual;
        _autorizacion = autorizacion;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct)
    {
        var (requisito, permisos) = Cache.GetOrAdd(typeof(TRequest), tipo =>
            (tipo.GetCustomAttribute<RequiereTipoDeUsuarioAttribute>(inherit: true),
             tipo.GetCustomAttribute<RequierePermisoAttribute>(inherit: true)?.Permisos.ToArray() ?? []));

        if (requisito is null)
            return FabricaDeRespuestas.Fallo<TResponse>(ProgramaErrors.AccesoDenegado);

        var rol = _actual.Rol ?? string.Empty;
        var esIntegracion = string.Equals(rol, TiposDeUsuario.Integracion, StringComparison.OrdinalIgnoreCase);
        var esServicioInterno = string.Equals(rol, TiposDeUsuario.ServicioInterno, StringComparison.OrdinalIgnoreCase);
        var esM2M = esIntegracion || esServicioInterno;
        var esExterno = string.Equals(rol, TiposDeUsuario.Postulante, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(rol, TiposDeUsuario.Becario, StringComparison.OrdinalIgnoreCase);
        var esSistema = string.Equals(rol, "Sistema", StringComparison.OrdinalIgnoreCase);
        var esPersonalInterno = string.Equals(rol, TiposDeUsuario.PersonalInterno, StringComparison.OrdinalIgnoreCase);

        // Cuentas de servicio, usuarios externos y procesos del sistema: solo [RequiereTipoDeUsuario].
        if (esM2M || esExterno || esSistema)
        {
            var exige2FA = requisito.Requiere2FA && !esM2M && !esSistema;
            if (!requisito.Permite(rol) || (exige2FA && !_actual.Tiene2FA))
                return FabricaDeRespuestas.Fallo<TResponse>(ProgramaErrors.AccesoDenegado);

            return await next();
        }

        // PersonalInterno: pasa aunque el atributo solo liste roles base si el contexto dinámico otorga el permiso.
        if (esPersonalInterno && _autorizacion is not null && permisos.Length > 0)
        {
            if (requisito.Requiere2FA && !_actual.Tiene2FA)
                return FabricaDeRespuestas.Fallo<TResponse>(ProgramaErrors.AccesoDenegado);

            var contextoPersonal = await _autorizacion.ObtenerContextoAsync(_actual.UsuarioId, ct);
            if (contextoPersonal is null)
                return FabricaDeRespuestas.Fallo<TResponse>(AutorizacionErrors.NoDisponible);
            if (!contextoPersonal.Activo || !contextoPersonal.TieneAlguno(permisos))
                return FabricaDeRespuestas.Fallo<TResponse>(ProgramaErrors.AccesoDenegado);

            return await next();
        }

        var exigeSegundoFactor = requisito.Requiere2FA;
        if (!requisito.Permite(rol) || (exigeSegundoFactor && !_actual.Tiene2FA))
            return FabricaDeRespuestas.Fallo<TResponse>(ProgramaErrors.AccesoDenegado);

        // Personal interno base (Dirección, Coordinador, Administrador Financiero): chequeo dinámico de permiso.
        if (_autorizacion is not null && permisos.Length > 0)
        {
            var contexto = await _autorizacion.ObtenerContextoAsync(_actual.UsuarioId, ct);
            if (contexto is null)
                return FabricaDeRespuestas.Fallo<TResponse>(AutorizacionErrors.NoDisponible);
            if (!contexto.Activo || !contexto.TieneAlguno(permisos))
                return FabricaDeRespuestas.Fallo<TResponse>(ProgramaErrors.AccesoDenegado);
        }

        return await next();
    }
}
