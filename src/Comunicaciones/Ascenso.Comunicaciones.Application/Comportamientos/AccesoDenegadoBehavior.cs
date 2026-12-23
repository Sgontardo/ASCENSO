using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Domain.Comun;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Ascenso.Comunicaciones.Application.Comportamientos;

/// <summary>
/// Aspecto (AOP) de control de acceso (HU-77, CA-77.4): cuando un caso de uso termina en acceso denegado, lo informa al
/// Área 7 para que la bitácora lo registre, sin que cada caso de uso tenga que acordarse. Las denegaciones de datos
/// ajenos (códigos <c>*.AccesoDenegado</c> distintos del general) se informan como <c>DatoAjeno</c>.
/// </summary>
public sealed class AccesoDenegadoBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IRegistroDeAccesosDenegados _registro;
    private readonly IUsuarioActual _usuario;
    private readonly ILogger<AccesoDenegadoBehavior<TRequest, TResponse>> _logger;

    public AccesoDenegadoBehavior(IRegistroDeAccesosDenegados registro, IUsuarioActual usuario,
        ILogger<AccesoDenegadoBehavior<TRequest, TResponse>> logger)
    {
        _registro = registro;
        _usuario = usuario;
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var respuesta = await next();
        if (respuesta is not Result { EsFallo: true } fallo || !EsDenegacion(fallo.Error) || _usuario.Id.Valor == Guid.Empty)
            return respuesta;

        var motivo = fallo.Error.Codigo == Error.AccesoDenegado.Codigo
            ? MotivosDeDenegacion.SinPermiso
            : MotivosDeDenegacion.DatoAjeno;
        try
        {
            await _registro.InformarAsync(new AccesoDenegadoInformado(_usuario.Id, typeof(TRequest).Name, motivo), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "No se pudo informar el acceso denegado de {Usuario} en {Operacion}.",
                _usuario.Id, typeof(TRequest).Name);
        }

        return respuesta;
    }

    private static bool EsDenegacion(Error error) => error.Codigo.EndsWith(".AccesoDenegado", StringComparison.Ordinal);
}
