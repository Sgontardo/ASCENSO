namespace Ascenso.Administracion.Domain.Comun;

/// <summary>
/// Hecho del negocio ocurrido en un agregado. Se nombra en pasado y es inmutable.
/// La unidad de trabajo lo convierte en una fila de bitácora y un mensaje de outbox.
/// </summary>
public interface IEventoDeDominio
{
    /// <summary>Identificador único del evento (para deduplicar entregas repetidas).</summary>
    Guid EventoId { get; }

    /// <summary>Fecha y hora en que ocurrió, tomada del reloj de la aplicación.</summary>
    DateTimeOffset OcurridoEn { get; }
}

/// <summary>Base para los eventos de dominio del contexto de Administración.</summary>
public abstract record EventoDeDominio(DateTimeOffset OcurridoEn) : IEventoDeDominio
{
    public Guid EventoId { get; init; } = Guid.NewGuid();
}

/// <summary>
/// Evento de algo que hizo la propia persona aunque lo registre un proceso o un servicio (un inicio de sesión que
/// llega de Keycloak, un acceso denegado que informa otro servicio). La bitácora la muestra a ella como actor, no al
/// proceso que lo trajo (HU-70 paso 2, HU-77).
/// </summary>
public interface IHechoDeLaPersona
{
    UsuarioId UsuarioId { get; }
}
