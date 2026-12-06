using System.Text.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using MediatR;

namespace Ascenso.Comunicaciones.Application.Notificaciones;

/// <summary>
/// Crea las notificaciones de un evento del catálogo (NotificarHito, HU-62). Corre en la transacción del consumo,
/// nunca en la del área de origen (RD-20). Devuelve cuántas notificaciones nuevas creó; un evento repetido crea 0.
/// </summary>
public sealed record NotificarHito(Guid EventoId, string Tipo, DateTimeOffset OcurridoEn, JsonElement Contenido)
    : IRequest<Result<int>>, IComando;

/// <summary>Intenta las entregas pendientes de una notificación (trabajo en segundo plano).</summary>
public sealed record EnviarNotificacion(Guid NotificacionId) : IRequest<Result>, IComando;

/// <summary>El destinatario abrió la notificación.</summary>
public sealed record MarcarNotificacionLeida(Guid NotificacionId) : IRequest<Result>, IComando;

internal sealed class ManejadoresDeNotificaciones :
    IRequestHandler<NotificarHito, Result<int>>,
    IRequestHandler<EnviarNotificacion, Result>,
    IRequestHandler<MarcarNotificacionLeida, Result>
{
    private readonly CatalogoDeNotificaciones _catalogo;
    private readonly INotificacionesRepository _notificaciones;
    private readonly IDirectorioDeDestinatarios _directorio;
    private readonly ICanalesDelPrograma _canalesDelPrograma;
    private readonly IEnumerable<ICanalDeEnvio> _canales;
    private readonly IPoliticaDeReintentos _reintentos;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;

    public ManejadoresDeNotificaciones(
        CatalogoDeNotificaciones catalogo, INotificacionesRepository notificaciones, IDirectorioDeDestinatarios directorio,
        ICanalesDelPrograma canalesDelPrograma, IEnumerable<ICanalDeEnvio> canales, IPoliticaDeReintentos reintentos,
        IUsuarioActual usuario, IReloj reloj)
    {
        _catalogo = catalogo;
        _notificaciones = notificaciones;
        _directorio = directorio;
        _canalesDelPrograma = canalesDelPrograma;
        _canales = canales;
        _reintentos = reintentos;
        _usuario = usuario;
        _reloj = reloj;
    }

    public async Task<Result<int>> Handle(NotificarHito comando, CancellationToken ct)
    {
        IReadOnlyList<SolicitudDeNotificacion> solicitudes;
        try
        {
            solicitudes = _catalogo.Traducir(comando.Tipo, comando.Contenido);
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException)
        {
            return Error.Validacion(ex.Message); // evento ilegible: no se reintenta
        }

        var evento = new ReferenciaDeEvento(comando.EventoId, comando.Tipo, comando.OcurridoEn);
        var creadas = new HashSet<(UsuarioId, string)>();
        var sinCorreo = new List<(Guid ProgramaId, string Nombre)>();

        foreach (var solicitud in solicitudes)
        {
            var creada = await CrearPara(solicitud, evento, creadas, ct);
            if (creada.EsFallo)
                return creada.Error;
            sinCorreo.AddRange(creada.Valor);
        }

        // FA-4: un solo aviso por evento al Coordinador del programa cuando alguien no tiene correo válido.
        foreach (var (programaId, nombres) in sinCorreo.GroupBy(s => s.ProgramaId, s => s.Nombre)
                     .Select(g => (g.Key, string.Join(", ", g.Distinct()))))
        {
            var aviso = await CrearPara(CatalogoDeNotificaciones.AvisoDeDestinatarioSinCorreo(programaId, nombres), evento, creadas, ct);
            if (aviso.EsFallo)
                return aviso.Error;
        }

        return creadas.Count;
    }

    /// <summary>Crea la notificación para cada destinatario resuelto; devuelve los que no tienen correo.</summary>
    private async Task<Result<IReadOnlyList<(Guid, string)>>> CrearPara(
        SolicitudDeNotificacion solicitud, ReferenciaDeEvento evento, HashSet<(UsuarioId, string)> creadas, CancellationToken ct)
    {
        var resueltos = await _directorio.ResolverAsync(solicitud.Destinatario, ct);
        if (resueltos.EsFallo)
            return resueltos.Error;

        var accion = AccionEsperada.Crear(solicitud.AccionEsperada, solicitud.FechaLimite);
        if (accion.EsFallo) return accion.Error;
        var contenido = ContenidoDeNotificacion.Crear(solicitud.QueOcurrio, accion.Valor, solicitud.Enlace);
        if (contenido.EsFallo) return contenido.Error;
        var canales = await _canalesDelPrograma.AdicionalesAsync(solicitud.ProgramaId, ct);

        var sinCorreo = new List<(Guid, string)>();
        foreach (var resuelto in resueltos.Valor)
        {
            if (creadas.Contains((resuelto.CuentaId, solicitud.Tipo))
                || await _notificaciones.ExisteAsync(evento.Id, resuelto.CuentaId, solicitud.Tipo, ct))
                continue; // I-N2, CA-62.5

            var destinatario = Destinatario.Crear(resuelto.CuentaId, resuelto.Tipo, resuelto.Nombre, resuelto.Correo);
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

    public async Task<Result> Handle(EnviarNotificacion comando, CancellationToken ct)
    {
        if (await _notificaciones.ObtenerAsync(new NotificacionId(comando.NotificacionId), ct) is not { } notificacion)
            return NotificacionesErrors.NotificacionNoEncontrado;

        var ahora = _reloj.Ahora;
        var titulo = _catalogo.TituloDe(notificacion.Tipo);
        foreach (var entrega in notificacion.Entregas
                     .Where(e => e.Estado == EstadoDeEntrega.Pendiente && e.ProximoIntentoEn <= ahora).ToList())
        {
            var canal = _canales.FirstOrDefault(c => c.Canal == entrega.Canal);
            var envio = canal is null
                ? Result.Fallo(new Error("Integracion.CanalNoConfigurado", $"No hay proveedor para el canal {entrega.Canal}."))
                : await EnviarSinExcepciones(canal, notificacion, titulo, ct);

            var registro = envio.EsExito
                ? notificacion.RegistrarEnvio(entrega.Canal, ahora)
                : notificacion.RegistrarFalla(entrega.Canal, envio.Error.Descripcion, _reintentos.MaximoDeIntentos, ahora);
            if (registro.EsFallo)
                return registro;
        }

        return Result.Exito();
    }

    private static async Task<Result> EnviarSinExcepciones(ICanalDeEnvio canal, Notificacion notificacion, string titulo, CancellationToken ct)
    {
        try
        {
            return await canal.EnviarAsync(notificacion, titulo, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Result.Fallo(new Error("Integracion.EnvioFallido", ex.Message));
        }
    }

    public async Task<Result> Handle(MarcarNotificacionLeida comando, CancellationToken ct) =>
        await _notificaciones.ObtenerAsync(new NotificacionId(comando.NotificacionId), ct) is { } notificacion
            ? notificacion.MarcarLeida(_usuario.Id, _reloj.Ahora)
            : NotificacionesErrors.NotificacionNoEncontrado;
}
