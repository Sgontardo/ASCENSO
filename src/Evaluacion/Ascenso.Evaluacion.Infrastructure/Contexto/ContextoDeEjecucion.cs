using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Infrastructure.Contexto;

/// <summary>
/// Quién ejecuta la operación en curso y con qué id de correlación. Vive por solicitud (scoped):
/// en la API lo llena el middleware a partir del JWT; en procesos de fondo (despachador del outbox)
/// actúa el usuario del sistema.
/// </summary>
public sealed class ContextoDeEjecucion : IUsuarioActual, ICorrelacion
{
    /// <summary>Identificador fijo con el que el sistema firma en la bitácora sus acciones automáticas.</summary>
    public static readonly UsuarioId IdDelSistema = new(Guid.Parse("00000000-0000-0000-0000-00000000a5c0"));

    public const string RolDelSistema = "Sistema";

    public UsuarioId Id { get; private set; }
    public string Rol { get; private set; } = "Anonimo";
    public IReadOnlySet<ProgramaId> ProgramasACargo { get; private set; } = new HashSet<ProgramaId>();
    public bool Tiene2FA { get; private set; }

    string ICorrelacion.Id => Correlacion;
    public string Correlacion { get; private set; } = Guid.NewGuid().ToString("N");

    public void EstablecerUsuario(
        UsuarioId id, string rol, IEnumerable<ProgramaId> programasACargo, bool tiene2FA, string? correlacion = null)
    {
        Id = id;
        Rol = rol;
        ProgramasACargo = programasACargo.ToHashSet();
        Tiene2FA = tiene2FA;
        if (!string.IsNullOrWhiteSpace(correlacion))
            Correlacion = correlacion;
    }

    public void EstablecerSistema(string? correlacion = null) =>
        EstablecerUsuario(IdDelSistema, RolDelSistema, Array.Empty<ProgramaId>(), tiene2FA: false, correlacion);
}

/// <summary>
/// Reloj real de la aplicación (UTC), recortado a microsegundos: la precisión de <c>timestamptz</c> en PostgreSQL.
/// Así la fecha que devuelve un comando es idéntica a la que se lee después (decisión 60 de 18).
/// </summary>
public sealed class RelojDelSistema : IReloj
{
    private const long TicksPorMicrosegundo = TimeSpan.TicksPerMillisecond / 1000;

    public DateTimeOffset Ahora => RecortarAMicrosegundos(DateTimeOffset.UtcNow);

    public static DateTimeOffset RecortarAMicrosegundos(DateTimeOffset momento) =>
        momento.AddTicks(-(momento.Ticks % TicksPorMicrosegundo));
}
