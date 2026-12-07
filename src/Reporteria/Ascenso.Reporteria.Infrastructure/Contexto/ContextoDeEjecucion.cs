using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Domain.Comun;

namespace Ascenso.Reporteria.Infrastructure.Contexto;

/// <summary>
/// Quién ejecuta la operación en curso y con qué id de correlación. Vive por solicitud (scoped): en la API lo
/// llena el middleware a partir del JWT; en procesos de fondo (outbox, trabajos de Hangfire) actúa el usuario
/// del sistema.
/// </summary>
public sealed class ContextoDeEjecucion : IUsuarioActual, ICorrelacion, IBecarioDelToken
{
    /// <summary>Identificador fijo con el que el sistema firma en la bitácora sus acciones automáticas.</summary>
    public static readonly UsuarioId IdDelSistema = new(Guid.Parse("00000000-0000-0000-0000-00000000a5c0"));

    public const string RolDelSistema = "Sistema";

    public UsuarioId Id { get; private set; }
    public string Rol { get; private set; } = "Anonimo";
    public bool Tiene2FA { get; private set; }

    /// <summary>Claim <c>becarioId</c> del JWT, si viene.</summary>
    public Guid? BecarioId { get; private set; }

    public void EstablecerBecario(Guid? becarioId) => BecarioId = becarioId;

    /// <summary>
    /// Cabecera Authorization de la solicitud, solo para reenviarla a otro servicio en nombre de la misma persona
    /// (contacto del donante en Programas, HU-68). La aplicación no la ve.
    /// </summary>
    public string? AutorizacionDeLaSolicitud { get; private set; }

    public void EstablecerAutorizacion(string? cabecera) => AutorizacionDeLaSolicitud = cabecera;

    /// <summary>Nombre del proceso programado cuando actúa el sistema (CA-70.2).</summary>
    public string? Proceso { get; private set; }

    string ICorrelacion.Id => Correlacion;
    public string Correlacion { get; private set; } = Guid.NewGuid().ToString("N");

    public void EstablecerUsuario(UsuarioId id, string rol, bool tiene2FA, string? correlacion = null)
    {
        Id = id;
        Rol = rol;
        Tiene2FA = tiene2FA;
        if (!string.IsNullOrWhiteSpace(correlacion))
            Correlacion = correlacion;
    }

    public void EstablecerSistema(string? correlacion = null, string? proceso = null)
    {
        EstablecerUsuario(IdDelSistema, RolDelSistema, tiene2FA: false, correlacion);
        Proceso = proceso;
    }
}

/// <summary>
/// Reloj real de la aplicación (UTC), recortado a microsegundos: la precisión de <c>timestamptz</c> en PostgreSQL.
/// </summary>
public sealed class RelojDelSistema : IReloj
{
    private const long TicksPorMicrosegundo = TimeSpan.TicksPerMillisecond / 1000;

    public DateTimeOffset Ahora => RecortarAMicrosegundos(DateTimeOffset.UtcNow);

    public static DateTimeOffset RecortarAMicrosegundos(DateTimeOffset momento) =>
        momento.AddTicks(-(momento.Ticks % TicksPorMicrosegundo));
}
