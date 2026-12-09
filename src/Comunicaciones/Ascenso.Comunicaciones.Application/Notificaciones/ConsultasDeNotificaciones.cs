using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using MediatR;

namespace Ascenso.Comunicaciones.Application.Notificaciones;

/// <summary>Centro de notificaciones del usuario autenticado: no leídas primero, paginado.</summary>
public sealed record ObtenerMisNotificaciones(int Pagina = 1, int Tamano = 20) : IRequest<Result<PaginaDeNotificaciones>>, IConsulta;

internal sealed class ConsultasDeNotificaciones : IRequestHandler<ObtenerMisNotificaciones, Result<PaginaDeNotificaciones>>
{
    public const int TamanoMaximo = 100;

    private readonly ILecturaDeNotificaciones _lectura;
    private readonly IUsuarioActual _usuario;

    public ConsultasDeNotificaciones(ILecturaDeNotificaciones lectura, IUsuarioActual usuario)
    {
        _lectura = lectura;
        _usuario = usuario;
    }

    public async Task<Result<PaginaDeNotificaciones>> Handle(ObtenerMisNotificaciones consulta, CancellationToken ct)
    {
        if (consulta.Pagina < 1 || consulta.Tamano < 1 || consulta.Tamano > TamanoMaximo)
            return Error.Validacion($"La página empieza en 1 y el tamaño va de 1 a {TamanoMaximo}.");
        return await _lectura.DelUsuarioAsync(_usuario.Id, consulta.Pagina, consulta.Tamano, ct);
    }
}

/// <summary>Al crearse una notificación (ya confirmada), se empuja al centro del destinatario si está conectado (CA-62.4).</summary>
internal sealed class EmpujarNotificacionCreada : IManejadorDeEvento<NotificacionCreada>
{
    private readonly ILecturaDeNotificaciones _lectura;
    private readonly IEmisorEnTiempoReal _emisor;

    public EmpujarNotificacionCreada(ILecturaDeNotificaciones lectura, IEmisorEnTiempoReal emisor)
    {
        _lectura = lectura;
        _emisor = emisor;
    }

    public async Task<Result> Manejar(NotificacionCreada evento, CancellationToken ct = default)
    {
        if (await _lectura.PorIdAsync(evento.NotificacionId, ct) is { } notificacion)
            await _emisor.EmitirAsync(evento.DestinatarioId, notificacion, ct);
        return Result.Exito();
    }
}
