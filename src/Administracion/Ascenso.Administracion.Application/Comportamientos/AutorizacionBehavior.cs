using System.Collections.Concurrent;
using System.Reflection;
using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Autorizacion;
using Ascenso.Administracion.Domain.Autorizacion;
using Ascenso.Administracion.Domain.Comun;
using MediatR;

namespace Ascenso.Administracion.Application.Comportamientos;

/// <summary>
/// Aspecto (AOP) de autorización por permiso (HU-77, RD-23): un request marcado con <see cref="RequierePermisoAttribute"/>
/// solo se ejecuta si el tipo de usuario tiene ese permiso ahora mismo, con alcance y sin conflicto sobre el dato. Va
/// antes de la transacción: la denegación se registra en su propia transacción y la respuesta es siempre la misma
/// (CA-77.4).
/// </summary>
public sealed class AutorizacionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private const string Servicio = "Administracion";
    private static readonly ConcurrentDictionary<Type, string?> PermisoPorTipo = new();

    private readonly IUsuarioActual _usuario;
    private readonly IFuenteDeContextoDeAutorizacion _fuente;
    private readonly ISender _sender;

    public AutorizacionBehavior(IUsuarioActual usuario, IFuenteDeContextoDeAutorizacion fuente, ISender sender)
    {
        _usuario = usuario;
        _fuente = fuente;
        _sender = sender;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var permiso = PermisoPorTipo.GetOrAdd(typeof(TRequest), t => t.GetCustomAttribute<RequierePermisoAttribute>()?.Permiso);
        if (permiso is null)
            return await next();

        var contexto = await _fuente.ObtenerAsync(_usuario.Id, new[] { _usuario.Rol }, ct);
        var recurso = (request as IRecursoProtegido)?.Recurso;
        var decision = ServicioDeAutorizacion.Autorizar(contexto, _usuario.Tiene2FA, permiso, recurso);
        if (decision.Permitido)
            return await next();

        if (_usuario.Id != default)
            await _sender.Send(new RegistrarAccesoDenegado(_usuario.Id.Valor, permiso, decision.Motivo!.Value, Servicio,
                recurso?.ProgramaId, recurso?.PersonaId ?? recurso?.PropietarioId), ct);
        return FabricaDeResultados.Fallo<TResponse>(Error.AccesoDenegado);
    }
}
