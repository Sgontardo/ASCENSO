using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;

namespace Ascenso.Programas.Infrastructure.Auditing;

/// <summary>
/// Escritor inmutable de la bitácora de auditoría (3.2.1, RN-03, specs/bitacora-auditoria.spec.md).
/// Persiste en la misma transacción que el agregado raíz.
/// </summary>
public sealed class BitacoraWriter : IBitacora
{
    private readonly BecasDbContext _context;

    public BitacoraWriter(BecasDbContext context)
    {
        _context = context;
    }

    public async Task RegistrarAsync(BitacoraEntry entrada, CancellationToken ct = default)
    {
        var entity = new BitacoraEntryEntity
        {
            Id = Guid.NewGuid(),
            Evento = entrada.Evento,
            ActorId = entrada.ActorId,
            ActorRol = entrada.ActorRol,
            FechaHora = entrada.FechaHora,
            AgregadoId = entrada.AgregadoId,
            Justificacion = entrada.Justificacion,
            Datos = entrada.Datos != null ? JsonSerializer.Serialize(entrada.Datos) : null
        };

        await _context.Bitacora.AddAsync(entity, ct);
    }
}
