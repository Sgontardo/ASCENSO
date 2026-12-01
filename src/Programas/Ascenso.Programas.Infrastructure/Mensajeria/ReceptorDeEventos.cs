using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

/// <summary>Sobre de los eventos entre servicios (acordado el 25-nov; es el del Área 2).</summary>
public sealed record SobreDeEvento(
    Guid EventoId,
    string Tipo,
    string Origen,
    DateTimeOffset OcurridoEn,
    string? Correlacion,
    JsonElement Contenido);

/// <summary>
/// Reacción del Área 3 a un evento de otro servicio, por su <c>tipo</c>. Hoy no hay ninguna: los eventos que consume
/// el Área 3 (RankingEmitido, BecaRevocada, DesembolsoPagado…) llegan con la HU-33 y siguientes (design decisión 8).
/// </summary>
public interface IManejadorDeEventoDeIntegracion
{
    string Tipo { get; }
    Task ManejarAsync(JsonElement contenido, CancellationToken ct);
}

/// <summary>
/// Recibe los eventos de otros servicios: descarta los duplicados por <c>eventoId</c>, invoca el manejador de su tipo
/// (si existe) y registra el evento como procesado, todo en una transacción (design decisión 8).
/// </summary>
public sealed class ReceptorDeEventos
{
    private readonly BecasDbContext _db;
    private readonly IReadOnlyDictionary<string, List<IManejadorDeEventoDeIntegracion>> _manejadores;
    private readonly IReloj _reloj;
    private readonly ILogger<ReceptorDeEventos> _logger;

    public ReceptorDeEventos(
        BecasDbContext db,
        IEnumerable<IManejadorDeEventoDeIntegracion> manejadores,
        IReloj reloj,
        ILogger<ReceptorDeEventos> logger)
    {
        _db = db;
        // HU-39: un mismo tipo de evento puede alimentar varios modelos (p. ej. réplica de estados de beca e historial).
        _manejadores = manejadores.GroupBy(m => m.Tipo, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        _reloj = reloj;
        _logger = logger;
    }

    /// <summary>Devuelve <c>false</c> si el evento ya se había procesado.</summary>
    public async Task<bool> RecibirAsync(SobreDeEvento sobre, CancellationToken ct = default)
    {
        if (await _db.EventosProcesados.AnyAsync(e => e.EventoId == sobre.EventoId, ct))
            return false;

        await using var transaccion = await _db.Database.BeginTransactionAsync(ct);

        if (_manejadores.TryGetValue(sobre.Tipo, out var manejadores))
            foreach (var manejador in manejadores)
                await manejador.ManejarAsync(sobre.Contenido, ct);
        else
            _logger.LogInformation("[{Correlacion}] Evento {Tipo} de {Origen} sin manejador en Programas; se registra y se ignora",
                sobre.Correlacion, sobre.Tipo, sobre.Origen);

        _db.EventosProcesados.Add(new EventoProcesado
        {
            EventoId = sobre.EventoId,
            Tipo = sobre.Tipo,
            Origen = sobre.Origen,
            ProcesadoEn = _reloj.Ahora
        });

        try
        {
            await _db.SaveChangesAsync(ct);
            await transaccion.CommitAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // El mismo evento llegó dos veces al mismo tiempo: lo procesó la otra solicitud.
            await transaccion.RollbackAsync(ct);
            return false;
        }
    }
}
