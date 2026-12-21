using Ascenso.GestionDeBecas.Application.Consultas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Application.Abstracciones;

/// <summary>Opciones de aplicación del microservicio (p. ej. moneda por defecto configurable vía GestionDeBecas__MonedaPorDefecto).</summary>
public sealed record OpcionesDeGestionDeBecas
{
    public string MonedaPorDefecto { get; init; } = "USD";
}

/// <summary>Puerto de persistencia del agregado <see cref="Beca"/> (docs/ddd/area-5/09 y 12).</summary>
public interface IBecaRepository
{
    Task<Beca?> ObtenerPorIdAsync(BecaId becaId, CancellationToken ct = default);

    /// <summary>Obtiene la beca adquiriendo bloqueo de fila (<c>SELECT … FOR UPDATE</c>) para serializar transiciones.</summary>
    Task<Beca?> ObtenerPorIdConBloqueoAsync(BecaId becaId, CancellationToken ct = default);

    Task<Result<Beca>> ObtenerParaSuspensionAsync(BecaId becaId, CancellationToken ct, bool bloquear = true);

    /// <summary>Localiza una beca por su <see cref="OfertaId"/> de origen para garantizar unicidad e idempotencia (INV-BEC-13).</summary>
    Task<Beca?> ObtenerPorOfertaIdAsync(OfertaId ofertaId, CancellationToken ct = default);

    Task GuardarAsync(Beca beca, CancellationToken ct = default);
}

/// <summary>Puerto de consultas de lectura sin bloqueo sobre becas (CQRS ligero, design.md §6).</summary>
public interface IBecasQueries
{
    Task<List<Guid>> CandidatasAsync(bool fin, Guid? despues, CancellationToken ct);
    Task<Seguimiento.CandidatoDeReporte[]> Vencidas(DateOnly dia, Guid despues, int lote, CancellationToken ct);
    Task<EstadoDeBecaParaPagosDto?> ObtenerEstadoParaPagosAsync(BecaId becaId, CancellationToken ct = default);
    Task<DetalleDeBecaDto?> ObtenerDetalleAsync(BecaId becaId, CancellationToken ct = default);
    Task<RenovacionesDeBecaDto?> ObtenerRenovacionesDelTitularAsync(BecaId becaId, PersonaId titular,
        CancellationToken ct = default);
}

/// <summary>
/// Unidad de trabajo transaccional: al confirmar (<see cref="ConfirmarAsync"/>), persiste los cambios del agregado,
/// la bitácora inmutable y los mensajes del outbox en la misma transacción (design.md §7).
/// </summary>
public interface IUnidadDeTrabajo
{
    Task IniciarTransaccionAsync(CancellationToken ct = default);
    Task ConfirmarAsync(CancellationToken ct = default);
    Task RevertirAsync(CancellationToken ct = default);
}

/// <summary>Reloj de aplicación para obtener la hora del servidor de forma determinista en pruebas.</summary>
public interface IReloj
{
    DateTimeOffset Ahora { get; }
}

/// <summary>Fila inmutable de auditoría asociada a un evento de dominio y su <see cref="ContextoDeDecision"/>.</summary>
public sealed record EntradaDeBitacora(
    Guid EventoId,
    Guid AgregadoId,
    string TipoDeEvento,
    Guid ActorId,
    string ActorRol,
    string Justificacion,
    DateTimeOffset OcurridoEn,
    string DatosJson);

/// <summary>Registro de auditoría inmutable (solo inserción, RN-03).</summary>
public interface IBitacoraDeAuditoria
{
    Task RegistrarAsync(EntradaDeBitacora entrada, CancellationToken ct = default);
}

/// <summary>Deduplicación de eventos entrantes en la misma transacción del caso de uso (design.md §4, docs/ddd/area-5/12).</summary>
public interface IRegistroDeEventosProcesados
{
    Task<bool> YaFueProcesadoAsync(Guid eventoId, string manejador, CancellationToken ct = default);
    Task MarcarProcesadoAsync(Guid eventoId, string manejador, DateTimeOffset procesadoEn, CancellationToken ct = default);
}

/// <summary>
/// Consulta al Área 7 (Administración · Calendario Académico) para resolver el código <c>AAAA-N</c>
/// a partir de <c>periodoAcademicoId</c> cuando <c>OfertaAceptada</c> no lo incluye explícitamente (D1).
/// </summary>
public interface IConsultaDePeriodos
{
    Task<Result<PeriodoAcademico>> ObtenerPorIdAsync(Guid periodoAcademicoId, CancellationToken ct = default);
}
