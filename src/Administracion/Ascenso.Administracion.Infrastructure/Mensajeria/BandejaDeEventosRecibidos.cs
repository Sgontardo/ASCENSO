using System.Text.Json;
using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Administracion.Infrastructure.Mensajeria;

/// <summary>
/// Inbox: guarda una sola vez cada evento recibido de otro servicio (idempotencia por <c>eventoId</c>).
/// Los manejadores de cada HU lo procesan después; recibir nunca depende de que el procesamiento funcione.
/// </summary>
public sealed class BandejaDeEventosRecibidos
{
    private readonly AdministracionDbContext _db;
    private readonly IReloj _reloj;

    public BandejaDeEventosRecibidos(AdministracionDbContext db, IReloj reloj)
    {
        _db = db;
        _reloj = reloj;
    }

    /// <summary>Devuelve true si el evento es nuevo, false si ya se había recibido.</summary>
    public async Task<bool> Recibir(
        Guid eventoId, string tipo, string? origen, DateTimeOffset? ocurridoEn, string? correlacion,
        JsonElement? contenido, CancellationToken ct = default)
    {
        if (await _db.EventosRecibidos.AnyAsync(e => e.EventoId == eventoId, ct))
            return false;

        _db.EventosRecibidos.Add(new EventoRecibido
        {
            EventoId = eventoId,
            Tipo = tipo,
            Origen = origen ?? string.Empty,
            OcurridoEn = ocurridoEn?.ToUniversalTime(), // timestamptz solo admite UTC: un sobre con otro desfase daba 500
            Correlacion = correlacion ?? string.Empty,
            Contenido = contenido?.GetRawText() ?? "{}",
            RecibidoEn = _reloj.Ahora
        });

        try
        {
            await _db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false; // el mismo evento llegó dos veces al mismo tiempo
        }
    }
}
