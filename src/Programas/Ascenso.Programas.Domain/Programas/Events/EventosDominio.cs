using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas.Events;

/// <summary>
/// Evento de dominio levantado cuando la Dirección registra un nuevo programa de becas (CA-26.1).
/// Contiene actor, fecha/hora y datos para bitácora (RN-03, bitacora-auditoria.spec.md §1).
/// </summary>
public sealed record ProgramaDeBecaRegistrado(
    Guid ProgramaId,
    Guid CoordinadorId,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn)
{
    public string? Nombre { get; init; }
    public Guid PeriodoInicioId { get; init; }
    public string? Cobertura { get; init; }
    public int Cupo { get; init; }
    public decimal PresupuestoTotal { get; init; }
}

/// <summary>
/// Evento de dominio levantado cuando la Dirección modifica los datos o aumenta el cupo (FA-5 y FA-5b).
/// Incluye el estado anterior y el nuevo para la bitácora (bitacora-auditoria.spec.md §1).
/// </summary>
public sealed record ProgramaDeBecaModificado(
    Guid ProgramaId,
    string NombreAnterior,
    string NombreNuevo,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn)
{
    public int CupoAnterior { get; init; }
    public int CupoNuevo { get; init; }
}

/// <summary>
/// Evento de dominio levantado cuando la Dirección asigna un nuevo Coordinador responsable (FA-6).
/// Registra anterior y nuevo para la bitácora (bitacora-auditoria.spec.md §1).
/// </summary>
public sealed record CoordinadorDeProgramaAsignado(
    Guid ProgramaId,
    Guid CoordinadorAnteriorId,
    Guid CoordinadorNuevoId,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>
/// Evento de dominio levantado cuando el Coordinador responsable guarda la configuración sin enviarla (HU-27 FA-1).
/// Lleva el resumen de apartados modificados para la bitácora (configuracion-completitud.spec.md §4).
/// </summary>
public sealed record ConfiguracionDeProgramaGuardada(
    Guid ProgramaId,
    Guid ActorId,
    IReadOnlyList<string> ApartadosModificados,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>
/// Evento de dominio levantado cuando el Coordinador envía la configuración completa a aprobación (CA-27.1).
/// El programa queda Pendiente de aprobación y se notifica a la Dirección.
/// </summary>
public sealed record ConfiguracionDeProgramaEnviada(
    Guid ProgramaId,
    Guid ActorId,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>
/// Evento de dominio levantado cuando la Dirección aprueba un programa Pendiente de aprobación (CA-28.1).
/// El programa queda Vigente; se avisa al Coordinador que ya puede publicar convocatorias.
/// </summary>
public sealed record ProgramaDeBecaAprobado(
    Guid ProgramaId,
    Guid DecisorId,
    Guid CoordinadorId,
    int VersionRevisada,
    string? Comentario,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>
/// Evento de dominio levantado cuando la Dirección devuelve un programa con observaciones (CA-28.2).
/// El programa vuelve a En configuración; el Coordinador recibe las observaciones.
/// </summary>
public sealed record ProgramaDeBecaDevuelto(
    Guid ProgramaId,
    Guid DecisorId,
    Guid CoordinadorId,
    int VersionRevisada,
    string Observaciones,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>
/// HU-29 (CA-29.2): se registró un aporte de un donante a un programa para un periodo. Lleva el presupuesto
/// total resultante para el modelo de lectura del presupuesto (HU-32).
/// </summary>
public sealed record AporteRegistrado(
    Guid ProgramaId,
    Guid AporteId,
    Guid DonanteId,
    Guid PeriodoAcademicoId,
    decimal Monto,
    decimal PresupuestoTotal,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>HU-29 (FA-4): se corrigió un aporte con un ajuste; la justificación va a la bitácora.</summary>
public sealed record AporteAjustado(
    Guid ProgramaId,
    Guid AjusteId,
    Guid AporteOriginalId,
    decimal Monto,
    string Justificacion,
    decimal PresupuestoTotal,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>HU-33 paso 5: monto (y cupo, si es oferta) comprometido; lleva el disponible resultante.</summary>
public sealed record PresupuestoReservado(
    Guid ProgramaId,
    Guid ReservaId,
    string Origen,
    Guid OrigenId,
    Guid PeriodoAcademicoId,
    decimal Monto,
    decimal Disponible,
    int CupoDisponible,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>HU-33 FA-1/FA-2: no se reservó; lleva el monto pedido, el disponible y el motivo.</summary>
public sealed record ReservaDePresupuestoRechazada(
    Guid ProgramaId,
    string Origen,
    Guid OrigenId,
    decimal MontoSolicitado,
    decimal Disponible,
    int CupoDisponible,
    string Motivo,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>HU-33 FA-4: se liberó lo no desembolsado de una reserva (y su cupo).</summary>
public sealed record PresupuestoLiberado(
    Guid ProgramaId,
    Guid ReservaId,
    string Origen,
    Guid OrigenId,
    decimal Monto,
    decimal Disponible,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

public sealed record DesembolsoImputado(Guid ProgramaId, Guid ReservaId, Guid BecaId, Guid OperacionId,
    decimal Monto, DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

public sealed record DesembolsoRevertido(Guid ProgramaId, Guid ReservaId, Guid BecaId, Guid OperacionId,
    Guid PagoOriginalId, decimal Monto, DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>
/// HU-32 (CA-32.4): cifras nuevas del programa tras cualquier cambio (aporte, ajuste, reserva, liberación, registro o
/// aprobación). Lo publica el proyector del modelo de lectura; el servicio de notificaciones lo empuja por SignalR.
/// </summary>
public sealed record PresupuestoDelProgramaActualizado(
    Guid ProgramaId,
    Guid CoordinadorId,
    decimal PresupuestoTotal,
    decimal Comprometido,
    decimal Desembolsado,
    decimal Disponible,
    int Cupo,
    int CupoDisponible,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

public sealed record SaldoDePeriodoLiberado(Guid ProgramaId, Guid ReservaId, Guid BecaId, Guid DesembolsoId,
    decimal Monto, DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);
