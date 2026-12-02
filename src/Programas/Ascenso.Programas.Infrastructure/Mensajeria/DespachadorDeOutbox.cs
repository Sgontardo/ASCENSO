using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

/// <summary>
/// Entrega los mensajes pendientes del outbox, en orden de ocurrencia (design decisión 6). Un mensaje entregado
/// queda con <c>EnviadoEn</c>; uno que falla suma un intento, guarda el error y se reintenta en la siguiente corrida.
/// </summary>
public sealed class DespachadorDeOutbox
{
    public const int LoteMaximo = 50;

    private readonly BecasDbContext _db;
    private readonly IPublicadorDeIntegracion _publicador;
    private readonly IReloj _reloj;
    private readonly ILogger<DespachadorDeOutbox> _logger;

    public DespachadorDeOutbox(
        BecasDbContext db, IPublicadorDeIntegracion publicador, IReloj reloj, ILogger<DespachadorDeOutbox> logger)
    {
        _db = db;
        _publicador = publicador;
        _reloj = reloj;
        _logger = logger;
    }

    /// <summary>Devuelve cuántos mensajes se entregaron en esta corrida.</summary>
    public async Task<int> DespacharPendientesAsync(CancellationToken ct = default)
    {
        var tiposConDestino = _publicador.TiposConDestino;
        if (tiposConDestino is { Count: 0 }) return 0;

        var consulta = _db.Outbox.Where(m => m.EnviadoEn == null);
        if (tiposConDestino is not null)
            consulta = consulta.Where(m => tiposConDestino.Contains(m.Tipo));

        var pendientes = await consulta
            .OrderBy(m => m.OcurridoEn)
            .Take(LoteMaximo)
            .ToListAsync(ct);

        var entregados = 0;
        foreach (var mensaje in pendientes)
        {
            try
            {
                await _publicador.Publicar(mensaje, ct);
                mensaje.EnviadoEn = _reloj.Ahora;
                mensaje.UltimoError = null;
                entregados++;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                mensaje.Intentos++;
                mensaje.UltimoError = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;
                _logger.LogWarning("[{Correlacion}] No se pudo entregar {Tipo} ({EventoId}), intento {Intento}: {Error}",
                    mensaje.Correlacion, mensaje.Tipo, mensaje.Id, mensaje.Intentos, ex.Message);
            }
        }

        await _db.SaveChangesAsync(ct);
        return entregados;
    }
}

/// <summary>Trabajo recurrente de Hangfire que corre el despachador cada minuto.</summary>
public sealed class TrabajoDespacharOutbox
{
    public const string Id = "programas-despachar-outbox";

    private readonly DespachadorDeOutbox _despachador;

    public TrabajoDespacharOutbox(DespachadorDeOutbox despachador) => _despachador = despachador;

    public Task Ejecutar() => _despachador.DespacharPendientesAsync();
}
