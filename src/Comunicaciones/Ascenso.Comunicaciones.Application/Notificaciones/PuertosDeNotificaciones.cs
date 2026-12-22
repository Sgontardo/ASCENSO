using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;

namespace Ascenso.Comunicaciones.Application.Notificaciones;

/// <summary>Notificaciones (escritura).</summary>
public interface INotificacionesRepository
{
    /// <summary>Clave de idempotencia (I-N2): evento de origen, destinatario y tipo.</summary>
    Task<bool> ExisteAsync(Guid eventoOrigenId, UsuarioId destinatario, string tipo, CancellationToken ct = default);
    Task<Notificacion?> ObtenerAsync(NotificacionId id, CancellationToken ct = default);
    void Agregar(Notificacion notificacion);
}

/// <summary>A quién pide notificar el catálogo, antes de resolver su cuenta y su correo.</summary>
public enum ClaseDeDestinatario
{
    /// <summary>Postulante del Área 1, por su PostulanteId.</summary>
    Postulante,

    /// <summary>Becario, por su BecarioId.</summary>
    Becario,

    /// <summary>Titular de una beca, por su BecaId (se resuelve con las proyecciones locales).</summary>
    TitularDeBeca,

    /// <summary>Usuario interno, por su UsuarioId (sub de Keycloak).</summary>
    Usuario,

    /// <summary>Todos los usuarios activos con un rol (p. ej. Direccion).</summary>
    Rol,

    /// <summary>Coordinador responsable del programa (Área 3).</summary>
    CoordinadorDelPrograma,

    /// <summary>
    /// Alguien sin cuenta en la plataforma (el donante, HU-68) con el nombre y el correo que trae el evento; no pasa por
    /// el directorio.
    /// </summary>
    Externo
}

public sealed record DestinatarioSolicitado(
    ClaseDeDestinatario Clase, Guid? Id = null, string? Rol = null, string? Nombre = null, string? Correo = null)
{
    public static DestinatarioSolicitado Postulante(Guid id) => new(ClaseDeDestinatario.Postulante, id);
    public static DestinatarioSolicitado Becario(Guid id) => new(ClaseDeDestinatario.Becario, id);
    public static DestinatarioSolicitado TitularDeBeca(Guid becaId) => new(ClaseDeDestinatario.TitularDeBeca, becaId);
    public static DestinatarioSolicitado Usuario(Guid id) => new(ClaseDeDestinatario.Usuario, id);
    public static DestinatarioSolicitado ConRol(string rol) => new(ClaseDeDestinatario.Rol, Rol: rol);
    public static DestinatarioSolicitado CoordinadorDe(Guid programaId) => new(ClaseDeDestinatario.CoordinadorDelPrograma, programaId);
    public static DestinatarioSolicitado Donante(Guid id, string? nombre, string correo) =>
        new(ClaseDeDestinatario.Externo, id, Nombre: nombre, Correo: correo);
}

/// <summary>Destinatario con su cuenta, nombre, correo y teléfono (ambos opcionales).</summary>
public sealed record DestinatarioResuelto(
    UsuarioId CuentaId, TipoDeDestinatario Tipo, string Nombre, string? Correo, string? Telefono = null);

/// <summary>
/// Resuelve la cuenta, el nombre y el correo (ResolutorDeDestinatarios): postulantes y becarios del Área 1, internos y
/// roles del Área 7 (Keycloak), coordinador del programa del Área 3. Error de integración si no se pudo consultar: el
/// evento se reintenta más tarde y no se pierde el aviso.
/// </summary>
public interface IDirectorioDeDestinatarios
{
    Task<Result<IReadOnlyList<DestinatarioResuelto>>> ResolverAsync(DestinatarioSolicitado destinatario, CancellationToken ct = default);
}

/// <summary>Canales adicionales que el programa tiene activados (FA-3), por ejemplo SMS.</summary>
public interface ICanalesDelPrograma
{
    Task<IReadOnlyList<Canal>> AdicionalesAsync(Guid? programaId, CancellationToken ct = default);
}

/// <summary>Proveedor de un canal externo (correo, SMS).</summary>
public interface ICanalDeEnvio
{
    Canal Canal { get; }
    Task<Result> EnviarAsync(Notificacion notificacion, string titulo, CancellationToken ct = default);
}

/// <summary>Proveedor SMS concreto (webhook del proveedor o respaldo en log).</summary>
public interface ICanalSms
{
    Task<Result> EnviarAsync(string telefono, string mensaje, CancellationToken ct = default);
}

/// <summary>Reintentos de envío configurados (3 por defecto).</summary>
public interface IPoliticaDeReintentos
{
    int MaximoDeIntentos { get; }
}

/// <summary>Empuja una notificación al centro de notificaciones del destinatario si está conectado (CA-62.4).</summary>
public interface IEmisorEnTiempoReal
{
    Task EmitirAsync(UsuarioId destinatario, NotificacionDto notificacion, CancellationToken ct = default);
}

/// <summary>Lado de lectura (CQRS) del centro de notificaciones.</summary>
public interface ILecturaDeNotificaciones
{
    Task<PaginaDeNotificaciones> DelUsuarioAsync(UsuarioId usuario, int pagina, int tamano, CancellationToken ct = default);
    Task<NotificacionDto?> PorIdAsync(NotificacionId id, CancellationToken ct = default);

    /// <summary>Notificaciones con alguna entrega pendiente cuyo intento ya toca.</summary>
    Task<IReadOnlyList<NotificacionId>> PendientesDeEnvioAsync(DateTimeOffset ahora, int lote, CancellationToken ct = default);
}

/// <summary>Notificación tal como la ve su destinatario. No incluye su correo ni datos técnicos de la entrega.</summary>
public sealed record NotificacionDto(
    Guid Id, string Tipo, string Titulo, string QueOcurrio, string AccionEsperada, DateTimeOffset? FechaLimite,
    string Enlace, EstadoDeNotificacion Estado, DateTimeOffset CreadaEn, DateTimeOffset? LeidaEn);

public sealed record PaginaDeNotificaciones(IReadOnlyList<NotificacionDto> Notificaciones, int Total, int NoLeidas, int Pagina, int Tamano);
