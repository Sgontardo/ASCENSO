using Becas.Domain.Shared;

namespace Becas.Domain.Programas.Events;

/// <summary>
/// Evento de dominio levantado cuando la Dirección registra un nuevo programa de becas (CA-26.1).
/// Contiene actor, fecha/hora y datos para bitácora (RN-03, bitacora-auditoria.spec.md §1).
/// </summary>
public sealed record ProgramaDeBecaRegistrado(
    Guid ProgramaId,
    Guid CoordinadorId,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>
/// Evento de dominio levantado cuando la Dirección modifica un programa en estado EnConfiguracion (FA-5).
/// Incluye el estado anterior y el nuevo para la bitácora (bitacora-auditoria.spec.md §1).
/// </summary>
public sealed record ProgramaDeBecaModificado(
    Guid ProgramaId,
    string NombreAnterior,
    string NombreNuevo,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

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
