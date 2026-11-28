namespace Ascenso.Programas.Application.Abstractions;

/// <summary>
/// Entrada estructurada para la bitácora de auditoría (RN-03, specs/bitacora-auditoria.spec.md).
/// </summary>
public sealed record BitacoraEntry(
    string Evento,
    Guid ActorId,
    string ActorRol,
    DateTimeOffset FechaHora,
    Guid AgregadoId,
    string Justificacion,
    object? Datos = null);

/// <summary>
/// Puerto para el registro inmutable de auditoría (2.1.5, RN-03).
/// </summary>
public interface IBitacora
{
    Task RegistrarAsync(BitacoraEntry entrada, CancellationToken ct = default);
}
