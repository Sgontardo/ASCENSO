using System.Text.Json;
using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Infrastructure.Contexto;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Reporteria.Infrastructure.Mensajeria;

/// <summary>Evento de la bandeja de entrada listo para su manejador.</summary>
public sealed record EventoRecibidoParaProcesar(
    Guid EventoId, string Tipo, string Origen, DateTimeOffset? OcurridoEn, DateTimeOffset RecibidoEn, JsonElement Contenido);

/// <summary>Reacciona a un tipo de evento recibido de otro servicio. Debe ser idempotente (entrega al menos una vez).</summary>
public interface IManejadorDeEventoRecibido
{
    bool Atiende(string tipo);
    Task<Result> ManejarAsync(EventoRecibidoParaProcesar evento, CancellationToken ct);
}

/// <summary>
/// Procesa la bandeja de eventos recibidos: cada evento pendiente pasa por los manejadores de su tipo, en su propio
/// alcance y como usuario del sistema. Si el manejador falla, el evento queda pendiente y se reintenta en la siguiente
/// pasada; un evento ilegible, inválido o sin manejador se marca procesado para no bloquear la bandeja.
/// </summary>
public sealed class ProcesadorDeEventosRecibidos
{
    public const int TamanoDeLote = 50;

    private readonly IServiceScopeFactory _alcances;
    private readonly ILogger<ProcesadorDeEventosRecibidos> _logger;

    public ProcesadorDeEventosRecibidos(IServiceScopeFactory alcances, ILogger<ProcesadorDeEventosRecibidos> logger)
    {
        _alcances = alcances;
        _logger = logger;
    }

    /// <summary>Procesa un lote; devuelve cuántos eventos quedaron procesados.</summary>
    public async Task<int> ProcesarPendientes(CancellationToken ct = default)
    {
        List<Guid> pendientes;
        await using (var alcance = _alcances.CreateAsyncScope())
        {
            pendientes = await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().EventosRecibidos
                .Where(e => e.ProcesadoEn == null)
                .OrderBy(e => e.RecibidoEn)
                .Select(e => e.EventoId)
                .Take(TamanoDeLote)
                .ToListAsync(ct);
        }

        var procesados = 0;
        foreach (var id in pendientes)
            if (await Procesar(id, ct))
                procesados++;
        return procesados;
    }

    private async Task<bool> Procesar(Guid eventoId, CancellationToken ct)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        var servicios = alcance.ServiceProvider;
        var db = servicios.GetRequiredService<ReporteriaDbContext>();
        var recibido = await db.EventosRecibidos.SingleAsync(e => e.EventoId == eventoId, ct);
        servicios.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema(recibido.Correlacion, "ProcesadorDeEventosRecibidos");

        try
        {
            using var documento = JsonDocument.Parse(recibido.Contenido);
            var evento = new EventoRecibidoParaProcesar(recibido.EventoId, recibido.Tipo, recibido.Origen,
                recibido.OcurridoEn, recibido.RecibidoEn, documento.RootElement);

            foreach (var manejador in servicios.GetServices<IManejadorDeEventoRecibido>().Where(m => m.Atiende(recibido.Tipo)))
            {
                var resultado = await manejador.ManejarAsync(evento, ct);
                if (resultado.EsFallo && resultado.Error.Codigo.StartsWith("Validacion.", StringComparison.Ordinal))
                {
                    // Ilegible para este manejador: no se reintenta, pero los demás manejadores siguen.
                    _logger.LogError("El evento recibido {EventoId} ({Tipo}) no es válido para {Manejador} y se descarta: {Error}",
                        recibido.EventoId, recibido.Tipo, manejador.GetType().Name, resultado.Error);
                    continue;
                }
                if (resultado.EsFallo)
                {
                    _logger.LogWarning("El evento recibido {EventoId} ({Tipo}) no se pudo procesar: {Error}",
                        recibido.EventoId, recibido.Tipo, resultado.Error);
                    return false;
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or FormatException or ArgumentException
                                       or InvalidOperationException)
        {
            _logger.LogError(ex, "El evento recibido {EventoId} ({Tipo}) es ilegible; se descarta", recibido.EventoId, recibido.Tipo);
        }

        // El manejador confirmó su propia transacción; marcar procesado va aparte (al menos una vez).
        db.ChangeTracker.Clear();
        recibido = await db.EventosRecibidos.SingleAsync(e => e.EventoId == eventoId, ct);
        recibido.ProcesadoEn = servicios.GetRequiredService<IReloj>().Ahora;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

/// <summary>Trabajo de Hangfire que procesa la bandeja de eventos recibidos cada minuto.</summary>
public sealed class TrabajoProcesarEventosRecibidos
{
    public const string Id = "reporteria-procesar-eventos-recibidos";

    private readonly ProcesadorDeEventosRecibidos _procesador;

    public TrabajoProcesarEventosRecibidos(ProcesadorDeEventosRecibidos procesador) => _procesador = procesador;

    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    public Task Ejecutar() => _procesador.ProcesarPendientes();
}
