using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ascenso.Postulaciones.Infrastructure.Mensajeria;

public sealed class DespachadorDeOutbox(
    PostulacionesDbContext db,
    IReloj reloj,
    ILogger<DespachadorDeOutbox> logger)
{
    public async Task ProcesarPendientesAsync(CancellationToken cancellationToken = default)
    {
        var pendientes = await db.Outbox
            .Where(x => x.ProcesadoEn == null)
            .OrderBy(x => x.OcurridoEn)
            .Take(50)
            .ToListAsync(cancellationToken);

        foreach (var mensaje in pendientes)
        {
            logger.LogInformation("Despachando evento de outbox {EventoId} ({Nombre})", mensaje.EventoId, mensaje.Nombre);
            mensaje.ProcesadoEn = reloj.AhoraUtc;
        }

        if (pendientes.Count > 0)
            await db.SaveChangesAsync(cancellationToken);
    }
}
