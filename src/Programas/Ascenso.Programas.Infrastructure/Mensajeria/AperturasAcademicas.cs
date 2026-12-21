using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Aperturas;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

/// <summary>Persistencia de aperturas académicas en el outbox del servicio (una fila por evento determinista).</summary>
public sealed class RepositorioDeAperturasAcademicas : IRepositorioDeAperturasAcademicas
{
    private readonly BecasDbContext _db;

    public RepositorioDeAperturasAcademicas(BecasDbContext db) => _db = db;

    public async Task<IReadOnlyList<ProgramaDeBeca>> ObtenerProgramasVigentesAsync(CancellationToken ct = default)
        => await _db.Programas.AsNoTracking()
            .Where(p => p.Estado == EstadoPrograma.Vigente && p.Configuracion != null)
            .ToListAsync(ct);

    public Task<bool> ExisteEventoAsync(Guid eventoId, CancellationToken ct = default)
        => _db.Outbox.AsNoTracking().AnyAsync(m => m.Id == eventoId, ct);

    public async Task AgregarEventoAsync(MensajeDeApertura mensaje, CancellationToken ct = default)
    {
        if (await ExisteEventoAsync(mensaje.EventoId, ct)) return;
        await _db.Outbox.AddAsync(new MensajeDeOutbox
        {
            Id = mensaje.EventoId,
            Tipo = mensaje.Tipo,
            OcurridoEn = mensaje.OcurridoEn,
            Correlacion = mensaje.Correlacion,
            Contenido = mensaje.ContenidoJson
        }, ct);
        await _db.SaveChangesAsync(ct);
    }
}


