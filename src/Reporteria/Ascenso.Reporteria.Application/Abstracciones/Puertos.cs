using Ascenso.Reporteria.Domain.Comun;

namespace Ascenso.Reporteria.Application.Abstracciones;

/// <summary>
/// Unidad de trabajo: confirma en una sola transacción los cambios de los agregados, una fila de bitácora
/// por evento y un mensaje de outbox por evento (bitácora vía outbox local, DDD del proyecto §7.3).
/// </summary>
public interface IUnidadDeTrabajo
{
    Task<ITransaccion> IniciarTransaccionAsync(CancellationToken ct = default);

    /// <summary>
    /// Escribe bitácora y outbox y guarda los cambios. Lanza <see cref="ConflictoDeConcurrenciaException"/>
    /// si otra persona modificó el mismo agregado al mismo tiempo.
    /// </summary>
    Task ConfirmarAsync(CancellationToken ct = default);
}

public interface ITransaccion : IAsyncDisposable
{
    Task CompletarAsync(CancellationToken ct = default);
    Task RevertirAsync(CancellationToken ct = default);
}

/// <summary>Otra persona modificó el mismo agregado al mismo tiempo (concurrencia optimista).</summary>
public sealed class ConflictoDeConcurrenciaException : Exception
{
    public ConflictoDeConcurrenciaException(Exception? interna = null)
        : base("El agregado fue modificado por otra persona.", interna) { }
}

/// <summary>Persona autenticada en la solicitud actual, tomada del JWT de Keycloak.</summary>
public interface IUsuarioActual
{
    UsuarioId Id { get; }
    string Rol { get; }
    bool Tiene2FA { get; }
}

/// <summary>Fecha y hora actual de la aplicación (el dominio la recibe como parámetro).</summary>
public interface IReloj
{
    DateTimeOffset Ahora { get; }
}

/// <summary>Identificador de correlación de la operación en curso (log técnico y bitácora).</summary>
public interface ICorrelacion
{
    string Id { get; }
}

/// <summary>
/// Manejador de un evento de dominio dentro de este servicio. El despachador del outbox lo invoca en su
/// propia transacción (consistencia eventual).
/// </summary>
public interface IManejadorDeEvento<in TEvento> where TEvento : IEventoDeDominio
{
    Task<Result> Manejar(TEvento evento, CancellationToken ct = default);
}

/// <summary>El claim <c>becarioId</c> del JWT, si lo trae (así lo usa Desembolsos); si no, se ubica por el usuario.</summary>
public interface IBecarioDelToken
{
    Guid? BecarioId { get; }
}
