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
