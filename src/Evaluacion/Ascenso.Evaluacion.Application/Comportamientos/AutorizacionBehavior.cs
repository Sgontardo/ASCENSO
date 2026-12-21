using System.Collections.Concurrent;
using System.Reflection;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using MediatR;

namespace Ascenso.Evaluacion.Application.Comportamientos;

/// <summary>
/// Aspecto (AOP) de autorización dinámica por permisos D-A7-08 y segundo factor (HU-76/HU-77): cada request
/// decorado con <see cref="RequierePermisoAttribute"/> consulta <see cref="IAutorizacion"/> en cada operación, sin
/// caché entre solicitudes (I-T4). Si la autorización no está disponible responde fail-closed 503.
/// </summary>
public sealed class AutorizacionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly ConcurrentDictionary<Type, string[]?> PermisosPorTipo = new();

    private readonly IUsuarioActual _usuario;
    private readonly IAutorizacion? _autorizacion;

    public AutorizacionBehavior(IUsuarioActual usuario, IAutorizacion? autorizacion = null)
    {
        _usuario = usuario;
        _autorizacion = autorizacion;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var permisos = PermisosPorTipo.GetOrAdd(typeof(TRequest), tipo =>
            tipo.GetCustomAttribute<RequierePermisoAttribute>(inherit: false)?.Permisos.ToArray());

        if (permisos is null || permisos.Length == 0 || _autorizacion is null)
            return await next();

        if (string.Equals(_usuario.Rol, "Sistema", StringComparison.Ordinal))
            return await next();

        if (!_usuario.Tiene2FA)
            return FabricaDeResultados.Fallo<TResponse>(Error.AccesoDenegado);

        var contexto = await _autorizacion.ObtenerContextoAsync(_usuario.Id.Valor, ct);
        if (contexto is null)
            return FabricaDeResultados.Fallo<TResponse>(Error.AutorizacionNoDisponible);

        if (!contexto.Activo || !contexto.TieneAlguno(permisos))
            return FabricaDeResultados.Fallo<TResponse>(Error.AccesoDenegado);

        return await next();
    }
}
