using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;

namespace Ascenso.Comunicaciones.Application.Notificaciones;

/// <summary>
/// Crea las notificaciones de una solicitud para cada destinatario resuelto, una sola vez por evento, destinatario
/// y tipo (I-N2). Lo usan los hitos (HU-62) y los recordatorios (HU-63).
/// </summary>
internal sealed class CreadorDeNotificaciones
{
    private readonly INotificacionesRepository _notificaciones;
    private readonly IDirectorioDeDestinatarios _directorio;
    private readonly ICanalesDelPrograma _canalesDelPrograma;
    private readonly IReloj _reloj;

    public CreadorDeNotificaciones(INotificacionesRepository notificaciones, IDirectorioDeDestinatarios directorio,
        ICanalesDelPrograma canalesDelPrograma, IReloj reloj)
    {
        _notificaciones = notificaciones;
        _directorio = directorio;
        _canalesDelPrograma = canalesDelPrograma;
        _reloj = reloj;
    }

    /// <summary>Crea la notificación para cada destinatario resuelto; devuelve los que no tienen correo.</summary>
    public async Task<Result<IReadOnlyList<(Guid ProgramaId, string Nombre)>>> CrearAsync(
        SolicitudDeNotificacion solicitud, ReferenciaDeEvento evento, HashSet<(UsuarioId, string)> creadas, CancellationToken ct)
    {
        var resueltos = solicitud.Destinatario.Clase == ClaseDeDestinatario.Externo
            ? Result.Exito<IReadOnlyList<DestinatarioResuelto>>(new[]
            {
                new DestinatarioResuelto(new UsuarioId(solicitud.Destinatario.Id!.Value), TipoDeDestinatario.Donante,
                    solicitud.Destinatario.Nombre ?? "Donante", solicitud.Destinatario.Correo)
            })
            : await _directorio.ResolverAsync(solicitud.Destinatario, ct);
        if (resueltos.EsFallo)
            return resueltos.Error;
        var financiero = CatalogoDeNotificaciones.EsAvisoDeFinOConciliacion(solicitud.Tipo);
        if (financiero && resueltos.Valor.Count == 0)
            return new Error("Integracion.DestinatarioDeBecaPendiente",
                "El directorio aún no devolvió un destinatario para el aviso de beca.");
        if (CatalogoDeNotificaciones.EsAvisoDeSuspension(solicitud.Tipo) && resueltos.Valor.Count == 0)
            return new Error("Integracion.DestinatarioDeSuspensionPendiente",
                "El directorio aún no devolvió un destinatario para el aviso de suspensión.");

        var accion = AccionEsperada.Crear(solicitud.AccionEsperada, solicitud.FechaLimite);
        if (accion.EsFallo) return accion.Error;
        var contenido = ContenidoDeNotificacion.Crear(solicitud.QueOcurrio, accion.Valor, solicitud.Enlace,
            financiero || CatalogoDeNotificaciones.EsAvisoDeSuspension(solicitud.Tipo));
        if (contenido.EsFallo) return contenido.Error;
        var canales = await _canalesDelPrograma.AdicionalesAsync(solicitud.ProgramaId, ct);

        var sinCorreo = new List<(Guid, string)>();
        foreach (var resuelto in resueltos.Valor)
        {
            if (creadas.Contains((resuelto.CuentaId, solicitud.Tipo))
                || await _notificaciones.ExisteAsync(evento.Id, resuelto.CuentaId, solicitud.Tipo, ct))
                continue; // I-N2, CA-62.5

            var destinatario = Destinatario.Crear(resuelto.CuentaId, resuelto.Tipo, resuelto.Nombre, resuelto.Correo,
                resuelto.Telefono);
            if (destinatario.EsFallo) return destinatario.Error;

            var notificacion = Notificacion.Crear(solicitud.Tipo, evento, destinatario.Valor, contenido.Valor, canales,
                solicitud.ProgramaId, _reloj.Ahora);
            if (notificacion.EsFallo) return notificacion.Error;
            _notificaciones.Agregar(notificacion.Valor);
            creadas.Add((resuelto.CuentaId, solicitud.Tipo));

            if (!destinatario.Valor.TieneCorreo && solicitud.ProgramaId is { } programa
                && solicitud.Tipo != CatalogoDeNotificaciones.TipoDestinatarioSinCorreo)
                sinCorreo.Add((programa, destinatario.Valor.Nombre));
        }

        return sinCorreo;
    }
}
