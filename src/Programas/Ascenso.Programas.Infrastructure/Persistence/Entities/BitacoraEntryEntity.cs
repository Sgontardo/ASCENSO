namespace Ascenso.Programas.Infrastructure.Persistence.Entities;

/// <summary>
/// Modelo de persistencia para la bitácora de auditoría (specs/bitacora-auditoria.spec.md).
/// Inmutable: solo inserción (sin actualizaciones ni eliminaciones).
/// </summary>
public sealed class BitacoraEntryEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Evento { get; set; } = null!;
    public Guid ActorId { get; set; }
    public string ActorRol { get; set; } = null!;
    public DateTimeOffset FechaHora { get; set; }
    public Guid AgregadoId { get; set; }
    public string Justificacion { get; set; } = null!;
    public string? Datos { get; set; }
}
