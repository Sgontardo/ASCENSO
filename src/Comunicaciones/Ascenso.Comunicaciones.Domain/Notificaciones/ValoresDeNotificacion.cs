using System.Net.Mail;
using System.Text;
using Ascenso.Comunicaciones.Domain.Comun;

namespace Ascenso.Comunicaciones.Domain.Notificaciones;

/// <summary>Quién recibe la notificación, según el catálogo (docs/ddd/area-6/13-value-objects.md).</summary>
public enum TipoDeDestinatario
{
    Postulante,
    Becario,
    Interno,
    Donante
}

/// <summary>Canal externo de entrega. La plataforma (centro de notificaciones) es siempre implícita.</summary>
public enum Canal
{
    Correo,
    Sms
}

public enum EstadoDeEntrega
{
    Pendiente,
    Enviada,
    Fallida
}

public enum EstadoDeNotificacion
{
    Pendiente,
    Enviada,
    Fallida,
    Leida
}

/// <summary>
/// Destinatario con su cuenta en la plataforma (el "sub" del JWT, para el centro de notificaciones). Un correo con
/// formato inválido se descarta: la notificación queda solo en la plataforma (HU-62 FA-4).
/// </summary>
public sealed record Destinatario
{
    private Destinatario() => Nombre = string.Empty; // EF Core

    private Destinatario(UsuarioId cuentaId, TipoDeDestinatario tipo, string nombre, string? correo)
    {
        CuentaId = cuentaId;
        Tipo = tipo;
        Nombre = nombre;
        Correo = correo;
    }

    private Destinatario(UsuarioId cuentaId, TipoDeDestinatario tipo, string nombre, string? correo, string? telefono)
    {
        CuentaId = cuentaId;
        Tipo = tipo;
        Nombre = nombre;
        Correo = correo;
        Telefono = telefono;
    }

    public UsuarioId CuentaId { get; }
    public TipoDeDestinatario Tipo { get; }
    public string Nombre { get; }
    public string? Correo { get; }
    public string? Telefono { get; }

    public bool TieneCorreo => Correo is not null;
    public bool TieneTelefono => Telefono is not null;

    public static Result<Destinatario> Crear(UsuarioId cuentaId, TipoDeDestinatario tipo, string? nombre, string? correo,
        string? telefono = null)
    {
        if (cuentaId.Valor == Guid.Empty)
            return NotificacionesErrors.DestinatarioRequerido;

        return new Destinatario(cuentaId, tipo, string.IsNullOrWhiteSpace(nombre) ? "Usuario" : nombre.Trim(),
            EsCorreoValido(correo) ? correo!.Trim() : null, NormalizarTelefono(telefono));
    }

    private static bool EsCorreoValido(string? correo) =>
        !string.IsNullOrWhiteSpace(correo) && MailAddress.TryCreate(correo.Trim(), out var direccion)
        && direccion.Address == correo.Trim() && direccion.Host.Contains('.');

    /// <summary>
    /// Deja solo el <c>+</c> inicial (opcional) y los dígitos, descartando espacios y separadores habituales. Un
    /// valor vacío, con caracteres inválidos o fuera de 7 a 20 dígitos se trata como ausente (null).
    /// </summary>
    private static string? NormalizarTelefono(string? telefono)
    {
        var texto = telefono?.Trim();
        if (string.IsNullOrEmpty(texto)) return null;
        var limpio = new StringBuilder(texto.Length);
        var digitos = 0;
        for (var i = 0; i < texto.Length; i++)
        {
            var caracter = texto[i];
            if (caracter == '+')
            {
                if (i != 0) return null;
                limpio.Append('+');
            }
            else if (caracter is >= '0' and <= '9')
            {
                limpio.Append(caracter);
                digitos++;
            }
            else if (caracter is ' ' or '-' or '(' or ')')
            {
                continue;
            }
            else
            {
                return null;
            }
        }
        return digitos is < 7 or > 20 ? null : limpio.ToString();
    }
}

/// <summary>
/// Qué se espera que haga el destinatario (RD-27). <see cref="Ninguna"/> es un valor explícito; con fecha límite la
/// descripción no puede ser "Ninguna".
/// </summary>
public sealed record AccionEsperada
{
    public const string TextoNinguna = "Ninguna";

    private AccionEsperada() => Descripcion = TextoNinguna; // EF Core

    private AccionEsperada(string descripcion, DateTimeOffset? fechaLimite)
    {
        Descripcion = descripcion;
        FechaLimite = fechaLimite;
    }

    public string Descripcion { get; }
    public DateTimeOffset? FechaLimite { get; }

    public static readonly AccionEsperada Ninguna = new(TextoNinguna, null);

    public static Result<AccionEsperada> Crear(string? descripcion, DateTimeOffset? fechaLimite = null)
    {
        var texto = descripcion?.Trim() ?? string.Empty;
        if (texto.Length == 0 || string.Equals(texto, TextoNinguna, StringComparison.OrdinalIgnoreCase))
            return fechaLimite is null ? Ninguna : NotificacionesErrors.AccionConFechaSinDescripcion;
        return new AccionEsperada(texto, fechaLimite);
    }
}

/// <summary>Contenido de la notificación: qué ocurrió, la acción esperada y el enlace a la pantalla (I-N1).</summary>
public sealed record ContenidoDeNotificacion
{
    public const int LongitudMaxima = 1000;

    private ContenidoDeNotificacion() // EF Core
    {
        QueOcurrio = string.Empty;
        Accion = null!;
        Enlace = string.Empty;
    }

    private ContenidoDeNotificacion(string queOcurrio, AccionEsperada accion, string enlace)
    {
        QueOcurrio = queOcurrio;
        Accion = accion;
        Enlace = enlace;
    }

    public string QueOcurrio { get; }
    public AccionEsperada Accion { get; }
    public string Enlace { get; }

    public static Result<ContenidoDeNotificacion> Crear(string? queOcurrio, AccionEsperada accion, string? enlace,
        bool admitirDetalleExtenso = false)
    {
        var texto = queOcurrio?.Trim() ?? string.Empty;
        if (texto.Length == 0)
            return NotificacionesErrors.QueOcurrioRequerido;
        if (!admitirDetalleExtenso && texto.Length > LongitudMaxima)
            return NotificacionesErrors.ContenidoMuyLargo;
        var ruta = enlace?.Trim() ?? string.Empty;
        if (!ruta.StartsWith('/'))
            return NotificacionesErrors.EnlaceInvalido;
        return new ContenidoDeNotificacion(texto, accion, ruta);
    }
}

/// <summary>Evento de otra área que originó la notificación (idempotencia y trazabilidad).</summary>
public sealed record ReferenciaDeEvento(Guid Id, string Nombre, DateTimeOffset OcurridoEn)
{
    private ReferenciaDeEvento() : this(Guid.Empty, string.Empty, default) { } // EF Core
}
