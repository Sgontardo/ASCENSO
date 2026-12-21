using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Application.Abstracciones;

/// <summary>
/// HU-43: acceso al calendario a partir de un desembolso (la API solo conoce su id).
/// Lo implementa el repositorio del calendario en la capa de infraestructura (tarea 3.2).
/// </summary>
public interface ICalendarioPorDesembolsoRepository
{
    /// <summary>Lectura sin bloqueo ni tracking: sirve para saber de qué beca es el desembolso antes de pedir el OTP.</summary>
    Task<CalendarioDeDesembolsos?> ObtenerPorDesembolsoAsync(DesembolsoId desembolsoId, CancellationToken ct);

    /// <summary>
    /// Carga con tracking y bloqueo de fila (<c>SELECT … FOR UPDATE</c>): serializa las confirmaciones del mismo
    /// calendario (INV-CAL-06). Se guarda después con <see cref="ICalendarioDesembolsosRepository.ActualizarAsync"/>.
    /// </summary>
    Task<CalendarioDeDesembolsos?> ObtenerPorDesembolsoConBloqueoAsync(DesembolsoId desembolsoId, CancellationToken ct);
}

/// <summary>Un pago ya confirmado, tal como lo necesita la conciliación.</summary>
public sealed record PagoConfirmado(
    DesembolsoId DesembolsoId, BecarioId BecarioId, Dinero Monto, DateTimeOffset ConfirmadoEn);

/// <summary>HU-43 decisión 4: lectura de pagos confirmados y registro de las conciliaciones pendientes.</summary>
public interface IConciliacionDePagosRepository
{
    /// <summary>Desembolsos Pagados de la beca, con el instante en que se confirmaron.</summary>
    Task<IReadOnlyList<PagoConfirmado>> ObtenerPagosConfirmadosAsync(BecaId becaId, CancellationToken ct);

    /// <summary>Idempotencia: una conciliación por desembolso (los eventos de estado pueden llegar repetidos).</summary>
    Task<bool> ExisteParaDesembolsoAsync(DesembolsoId desembolsoId, CancellationToken ct);

    /// <summary>Solo modifica el contexto; guarda la unidad de trabajo.</summary>
    Task AgregarAsync(ConciliacionDePago conciliacion, CancellationToken ct);
}

/// <summary>Datos de pago de la universidad aliada según su convenio (Área 3). Solo la cuenta enmascarada.</summary>
public sealed record DatosDePagoDelConvenio(UniversidadId UniversidadId, string Banco, string CuentaEnmascarada);

/// <summary>
/// Datos bancarios de una universidad aliada para un pago directo. El contrato HTTP con el Área 3 sigue abierto
/// (design.md): mientras tanto se usa un adaptador simulado seleccionable por configuración.
/// </summary>
public interface IDatosDePagoDelConvenioPort
{
    /// <summary>Falla si la universidad no tiene convenio con datos de pago o si el Área 3 no responde.</summary>
    Task<Result<DatosDePagoDelConvenio>> ObtenerAsync(UniversidadId universidadId, CancellationToken ct);
}

/// <summary>Lado de lectura (CQRS) de la lista de desembolsos Programados.</summary>
public interface IDesembolsosProgramadosQueries
{
    Task<IReadOnlyList<DesembolsoProgramadoDto>> ObtenerProgramadosAsync(
        DateOnly? fecha, Guid? programaId, CancellationToken ct);

    Task<IReadOnlyList<DesembolsoProgramadoDto>> ObtenerProgramadosAsync(
        DateOnly? fecha, Guid? programaId, Guid? becaId, PeriodoAcademico? periodo, CancellationToken ct) =>
        ObtenerProgramadosAsync(fecha, programaId, ct);
}

/// <summary>
/// Servicio de conciliación para invocarse desde los manejadores de <c>BecaSuspendida</c>, <c>BecaRevocada</c> y
/// <c>BecaConcluida</c> (HU-45 y HU-48). Corre dentro de la transacción de quien lo invoca.
/// </summary>
public interface IConciliadorDePagos
{
    /// <summary>Devuelve cuántos pagos posteriores al cambio de estado registró.</summary>
    Task<Result<int>> ConciliarAsync(
        BecaId becaId, EstadoDeBecaParaCalendario nuevoEstado, DateTimeOffset instanteDelCambio, CancellationToken ct);
}
