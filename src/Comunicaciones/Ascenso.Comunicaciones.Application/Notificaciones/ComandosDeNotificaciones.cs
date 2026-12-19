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
    private readonly CreadorDeNotificaciones _creador;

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
        _creador = new CreadorDeNotificaciones(notificaciones, directorio, canalesDelPrograma, reloj);
    }

    public async Task<Result<int>> Handle(NotificarHito comando, CancellationToken ct)
    {
        IReadOnlyList<SolicitudDeNotificacion> solicitudes;
        var hechoId = comando.EventoId;
        try
        {
            solicitudes = _catalogo.Traducir(comando.Tipo, comando.Contenido);
            if (comando.Tipo == CatalogoDeNotificaciones.ResumenDeCancelaciones)
                hechoId = new CatalogoDeNotificaciones.Lector(comando.Tipo, comando.Contenido).Id("eventoDeFinDeBecaId");
            else if (comando.Tipo == CatalogoDeNotificaciones.PagoPosterior)
                hechoId = new CatalogoDeNotificaciones.Lector(comando.Tipo, comando.Contenido).Id("desembolsoId");
            else if (comando.Tipo == CatalogoDeNotificaciones.ResumenDeReanudaciones)
                hechoId = new CatalogoDeNotificaciones.Lector(comando.Tipo, comando.Contenido).Id("reactivacionId");
            else if (comando.Tipo != CatalogoDeNotificaciones.BecaReactivada &&
                     CatalogoDeNotificaciones.EsAvisoDeSuspension(comando.Tipo))
                hechoId = new CatalogoDeNotificaciones.Lector(comando.Tipo, comando.Contenido).Id("suspensionId");
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException)
        {
            return Error.Validacion(ex.Message); // evento ilegible: no se reintenta
        }

        var evento = new ReferenciaDeEvento(hechoId, comando.Tipo, comando.OcurridoEn);
        var creadas = new HashSet<(UsuarioId, string)>();
        var sinCorreo = new List<(Guid ProgramaId, string Nombre)>();

        foreach (var solicitud in solicitudes)
        {
            var creada = await _creador.CrearAsync(solicitud, evento, creadas, ct);
            if (creada.EsFallo)
                return creada.Error;
            sinCorreo.AddRange(creada.Valor);
        }

        // FA-4: un solo aviso por evento al Coordinador del programa cuando alguien no tiene correo válido.
        foreach (var (programaId, nombres) in sinCorreo.GroupBy(s => s.ProgramaId, s => s.Nombre)
                     .Select(g => (g.Key, string.Join(", ", g.Distinct()))))
        {
            var aviso = await _creador.CrearAsync(CatalogoDeNotificaciones.AvisoDeDestinatarioSinCorreo(programaId, nombres), evento, creadas, ct);
            if (aviso.EsFallo)
                return aviso.Error;
        }

        return creadas.Count;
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
