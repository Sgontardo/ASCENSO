using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Application.Abstracciones;

/// <summary>Repositorio del agregado ComiteEvaluador (uno por programa).</summary>
public interface IComiteEvaluadorRepository
{
    Task<ComiteEvaluador?> ObtenerDelPrograma(ProgramaId programaId, CancellationToken ct = default);

    /// <summary>
    /// Comités de todos los programas donde el usuario figura como miembro activo (CA-75.5).
    /// </summary>
    Task<IReadOnlyList<ComiteEvaluador>> ObtenerActivosDelMiembro(UsuarioId usuarioId, CancellationToken ct = default);

    /// <summary>Registra un comité nuevo; se guarda al confirmar la unidad de trabajo.</summary>
    void Agregar(ComiteEvaluador comite);
}

/// <summary>
/// Directorio de usuarios con el rol de Miembro del comité evaluador (Área 7 / Keycloak).
/// Puerto de salida con capa anticorrupción: el adaptador traduce el modelo de Keycloak (D-A2-08).
/// </summary>
public interface IDirectorioDeEvaluadores
{
    /// <summary>Usuarios con el rol de Miembro del comité evaluador cuyo nombre o correo coincide con el texto.</summary>
    Task<IReadOnlyList<MiembroCandidato>> Buscar(string texto, CancellationToken ct = default);

    /// <summary>El usuario como candidato, o null si no existe o no tiene el rol (HU-14 FA-2).</summary>
    Task<MiembroCandidato?> Obtener(UsuarioId usuarioId, CancellationToken ct = default);
}

/// <summary>
/// Unidad de trabajo: confirma en una sola transacción los cambios de los agregados, una fila de bitácora
/// por evento y un mensaje de outbox por evento (D-A2-03, D-A2-09).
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

/// <summary>Persona autenticada en la solicitud actual, tomada del JWT (D-A2-06).</summary>
public interface IUsuarioActual
{
    UsuarioId Id { get; }
    string Rol { get; }
    IReadOnlySet<ProgramaId> ProgramasACargo { get; }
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
/// propia transacción (consistencia eventual, p. ej. RD-39).
/// </summary>
public interface IManejadorDeEvento<in TEvento> where TEvento : IEventoDeDominio
{
    Task<Result> Manejar(TEvento evento, CancellationToken ct = default);
}

/// <summary>Registro de eventos ya procesados por cada manejador, para que la entrega repetida sea inocua.</summary>
public interface IRegistroDeEventosProcesados
{
    Task<bool> YaFueProcesado(Guid eventoId, string manejador, CancellationToken ct = default);
    Task MarcarProcesado(Guid eventoId, string manejador, CancellationToken ct = default);
}
