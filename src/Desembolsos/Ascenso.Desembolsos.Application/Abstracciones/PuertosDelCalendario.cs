using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Application.Abstracciones;

public interface ICalendarioDesembolsosRepository
{
    Task<bool> ExisteAsync(BecaId becaId, PeriodoAcademico periodo, CancellationToken ct);

    /// <summary>Lectura sin tracking.</summary>
    Task<CalendarioDeDesembolsos?> ObtenerPorBecaYPeriodoAsync(
        BecaId becaId, PeriodoAcademico periodo, CancellationToken ct);

    /// <summary>Con tracking, para que xmin detecte cambios concurrentes (409).</summary>
    Task<CalendarioDeDesembolsos?> ObtenerParaActualizarAsync(
        BecaId becaId, PeriodoAcademico periodo, CancellationToken ct);

    /// <summary>Solo modifica el contexto; guarda la unidad de trabajo.</summary>
    Task AgregarAsync(CalendarioDeDesembolsos calendario, CancellationToken ct);

    /// <summary>La fila debe haberse cargado con ObtenerParaActualizarAsync.</summary>
    Task ActualizarAsync(CalendarioDeDesembolsos calendario, CancellationToken ct);
}

/// <summary>Lado de lectura (CQRS): proyecta directo a DTOs, sin cargar agregados.</summary>
public interface ICalendarioDeDesembolsosQueries
{
    /// <summary>Becas Activas o Renovadas del periodo sin calendario.</summary>
    Task<IReadOnlyList<BecaPorProgramarDto>> ObtenerBecasPorProgramarAsync(
        PeriodoAcademico periodo, CancellationToken ct);

    /// <summary>
    /// HU-40 FA-4. True solo si hay al menos un desembolso no Cancelado y todos van a la universidad aliada.
    /// Sin calendario devuelve false.
    /// </summary>
    Task<bool> TodosVanALaUniversidadAsync(BecaId becaId, CancellationToken ct);
}

/// <summary>HU-49: consulta de solo lectura del calendario y desembolsos del Becario autenticado.</summary>
public interface IMisDesembolsosQueries
{
    Task<MisDesembolsosDto?> ObtenerMisDesembolsosAsync(
        BecarioId becarioId, PeriodoAcademico? periodo, CancellationToken ct);
}

public interface IBecasParaPagosRepository
{
    Task<BecaParaPagos?> ObtenerAsync(BecaId becaId, CancellationToken ct);
    Task AgregarAsync(BecaParaPagos beca, CancellationToken ct);

    /// <summary>Actualiza una réplica existente (la versión la decide el manejador con DebeAplicar).</summary>
    Task ActualizarAsync(BecaParaPagos beca, CancellationToken ct);
}

/// <summary>Respaldo HTTP hacia Seguimiento (Área 5) cuando la réplica aún no tiene la beca. Null si no existe.</summary>
public interface IBecaOtorgadaPort
{
    Task<BecaParaPagos?> ObtenerAsync(BecaId becaId, CancellationToken ct);
}

/// <summary>Calendario Académico (Área 7). Null si el periodo no existe.</summary>
public interface IConsultaDePeriodo
{
    Task<bool> CoincideAsync(Guid id, PeriodoAcademico codigo, DateOnly fecha, CancellationToken ct);
    Task<PeriodoDelCalendario?> ObtenerAsync(PeriodoAcademico codigo, CancellationToken ct);
    Task<PeriodoDelCalendario?> ObtenerActualAsync(CancellationToken ct);
}

/// <summary>
/// Avisos que deben salir aunque el comando se rechace (HU-42 FA-3). Se escriben en su propia transacción,
/// igual que IRegistroDeSeguridad, porque TransaccionBehavior descarta los eventos de un comando fallido.
/// </summary>
public interface IAvisosAlBecario
{
    Task SolicitarRegistroDeDatosDePagoAsync(BecaId becaId, BecarioId becarioId, CancellationToken ct);
}

/// <summary>Idempotencia de los consumidores: clave (manejador, eventoId). Se escribe en la transacción del comando.</summary>
public interface IEventosProcesados
{
    Task<bool> YaProcesadoAsync(string manejador, Guid eventoId, CancellationToken ct);
    Task MarcarAsync(string manejador, Guid eventoId, CancellationToken ct);
}
