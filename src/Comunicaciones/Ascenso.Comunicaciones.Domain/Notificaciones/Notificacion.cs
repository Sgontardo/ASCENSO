using Ascenso.Comunicaciones.Domain.Comun;

namespace Ascenso.Comunicaciones.Domain.Notificaciones;

/// <summary>
/// Aviso de un hito del proceso a un destinatario (HU-62, RF-29).
/// <para>Invariantes: I-N1 dice qué ocurrió y la acción esperada · I-N2 una por (evento de origen, destinatario,
/// tipo), que garantiza el índice único · I-N3 una falla de envío no toca el hecho de origen · I-N4 sin correo válido
/// solo queda en la plataforma (docs/ddd/area-6/06-agregado-notificacion.md).</para>
/// </summary>
public sealed class Notificacion : RaizDeAgregado
{
    public const int MaximoDeIntentosPorDefecto = 3;

    private readonly List<Entrega> _entregas = new();

    private Notificacion() { } // EF Core

    public NotificacionId Id { get; private set; }

    /// <summary>Tipo del catálogo (p. ej. "DesembolsoPagado").</summary>
    public string Tipo { get; private set; } = string.Empty;

    public ReferenciaDeEvento EventoOrigen { get; private set; } = null!;
    public Destinatario Destinatario { get; private set; } = null!;
    public ContenidoDeNotificacion Contenido { get; private set; } = null!;
    public Guid? ProgramaId { get; private set; }
    public IReadOnlyList<Entrega> Entregas => _entregas;
    public DateTimeOffset CreadaEn { get; private set; }
    public DateTimeOffset? LeidaEn { get; private set; }

    /// <summary>Estado calculado de las entregas y de la lectura (máquina de estados del agregado).</summary>
    public EstadoDeNotificacion Estado =>
        LeidaEn is not null ? EstadoDeNotificacion.Leida
        : _entregas.Any(e => e.Estado == EstadoDeEntrega.Fallida) ? EstadoDeNotificacion.Fallida
        : _entregas.Count > 0 && _entregas.All(e => e.Estado == EstadoDeEntrega.Enviada) ? EstadoDeNotificacion.Enviada
        : EstadoDeNotificacion.Pendiente;

    /// <summary>
    /// Crea la notificación Pendiente con una entrega por canal externo. Sin correo válido no hay entrega de correo
    /// (I-N4); los demás canales solo si el programa los activa (FA-3).
    /// </summary>
    public static Result<Notificacion> Crear(
        string tipo, ReferenciaDeEvento evento, Destinatario destinatario, ContenidoDeNotificacion contenido,
        IEnumerable<Canal> canalesAdicionales, Guid? programaId, DateTimeOffset ahora)
    {
        if (string.IsNullOrWhiteSpace(tipo))
            return NotificacionesErrors.TipoRequerido;

        var notificacion = new Notificacion
        {
            Id = NotificacionId.Nuevo(),
            Tipo = tipo.Trim(),
            EventoOrigen = evento,
            Destinatario = destinatario,
            Contenido = contenido,
            ProgramaId = programaId,
            CreadaEn = ahora
        };

        if (destinatario.TieneCorreo)
            notificacion._entregas.Add(new Entrega(Canal.Correo, ahora));
        foreach (var canal in canalesAdicionales.Where(c => c != Canal.Correo).Distinct())
            notificacion._entregas.Add(new Entrega(canal, ahora));

        notificacion.Registrar(new NotificacionCreada(
            notificacion.Id, destinatario.CuentaId, notificacion.Tipo, evento.Id, destinatario.TieneCorreo, ahora));
        return notificacion;
    }

    public Entrega? EntregaPor(Canal canal) => _entregas.SingleOrDefault(e => e.Canal == canal);

    public Result RegistrarEnvio(Canal canal, DateTimeOffset ahora)
    {
        if (EntregaPor(canal) is not { } entrega)
            return NotificacionesErrors.SinEntregaPorCanal;
        if (entrega.Estado != EstadoDeEntrega.Pendiente)
            return NotificacionesErrors.EntregaYaTerminada;

        entrega.MarcarEnviada(ahora);
        Registrar(new NotificacionEnviada(Id, Destinatario.CuentaId, canal, entrega.Intentos, ahora));
        return Result.Exito();
    }

    /// <summary>Suma un intento; al llegar a <paramref name="maxIntentos"/> la entrega queda Fallida (FA-1).</summary>
    public Result RegistrarFalla(Canal canal, string error, int maxIntentos, DateTimeOffset ahora)
    {
        if (EntregaPor(canal) is not { } entrega)
            return NotificacionesErrors.SinEntregaPorCanal;
        if (entrega.Estado != EstadoDeEntrega.Pendiente)
            return NotificacionesErrors.EntregaYaTerminada;

        if (entrega.RegistrarFalla(error, Math.Max(1, maxIntentos), ahora))
            Registrar(new NotificacionFallida(Id, Destinatario.CuentaId, canal, entrega.Intentos, entrega.UltimoError!, ahora));
        return Result.Exito();
    }

    /// <summary>Solo su destinatario la marca leída; abrirla otra vez no cambia nada.</summary>
    public Result MarcarLeida(UsuarioId usuario, DateTimeOffset ahora)
    {
        if (usuario != Destinatario.CuentaId)
            return NotificacionesErrors.NotificacionNoEncontrado; // una ajena no se revela
        LeidaEn ??= ahora;
        return Result.Exito();
    }
}
