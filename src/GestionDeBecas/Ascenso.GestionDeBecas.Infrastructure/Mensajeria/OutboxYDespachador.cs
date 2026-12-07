using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ascenso.GestionDeBecas.Infrastructure.Mensajeria;

/// <summary>Sobre común HTTP para eventos de integración entre áreas (docs/ddd/area-5/10, design.md §3 y §5).</summary>
public sealed record SobreDeEvento(
    Guid EventoId,
    string Tipo,
    string Origen,
    DateTimeOffset OcurridoEn,
    string? Correlacion,
    JsonElement Contenido);

public sealed record MensajeDeOutboxTraducido(string Tipo, string? Correlacion, string ContenidoJson);

public sealed class TraductorDeEventosDeOutbox
{
    public const string OrigenDelServicio = "Ascenso.GestionDeBecas";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public MensajeDeOutboxTraducido Traducir(IEventoDeDominio evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var (tipo, correlacion, carga) = evento switch
        {
            BecaOtorgada e => (
                nameof(BecaOtorgada),
                e.BecaId.ToString(),
                (object)new
                {
                    e.BecaId,
                    e.OfertaId,
                    e.BecarioId,
                    e.PersonaId,
                    e.ProgramaId,
                    e.UniversidadId,
                    e.Periodo,
                    e.PeriodoAcademicoId,
                    MontoAprobadoDelPeriodo = e.MontoAprobadoDelPeriodo.Monto,
                    Moneda = e.MontoAprobadoDelPeriodo.Moneda,
                    e.DuracionEnPeriodos,
                    e.CompromisoExigido,
                    e.VersionDeEstado,
                    e.Instante,
                }),
            BecaActivada e => (
                nameof(BecaActivada),
                e.BecaId.ToString(),
                new
                {
                    e.BecaId,
                    e.BecarioId,
                    e.PersonaId,
                    e.ProgramaId,
                    e.UniversidadId,
                    e.Periodo,
                    e.PeriodoAcademicoId,
                    MontoAprobadoDelPeriodo = e.MontoAprobadoDelPeriodo.Monto,
                    Moneda = e.MontoAprobadoDelPeriodo.Moneda,
                    e.CompromisoExigido,
                    e.VersionDeEstado,
                    e.Instante,
                }),
            _ => (evento.GetType().Name, null, (object)evento),
        };

        return new MensajeDeOutboxTraducido(tipo, correlacion, JsonSerializer.Serialize(carga, Json));
    }
}

/// <summary>
/// Despacha los mensajes pendientes de <c>outbox_mensajes</c> tomando bloqueo con <c>FOR UPDATE SKIP LOCKED</c>
/// para garantizar entrega única incluso ante trabajadores concurrentes.
/// </summary>
public sealed class DespachadorDeOutbox(
    GestionDeBecasDbContext db,
    IHttpClientFactory httpClientFactory,
    IConfiguration configuracion,
    IReloj reloj,
    ILogger<DespachadorDeOutbox> logger)
{
    public const string NombreHttpClient = "OutboxEventos";
    private const int TamanoDeLote = 25;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    public async Task<int> DespacharPendientesAsync(CancellationToken ct = default)
    {
        var destinos = ResolverDestinos(configuracion);
        if (destinos.Count == 0)
            return 0;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var pendientes = await db.OutboxMensajes
            .FromSqlInterpolated(
                $"SELECT * FROM outbox_mensajes WHERE procesado_en IS NULL ORDER BY creado_en LIMIT {TamanoDeLote} FOR UPDATE SKIP LOCKED")
            .ToListAsync(ct);

        if (pendientes.Count == 0)
        {
            await tx.CommitAsync(ct);
            return 0;
        }

        var cliente = httpClientFactory.CreateClient(NombreHttpClient);
        var entregados = 0;

        foreach (var mensaje in pendientes)
        {
            mensaje.Intentos++;

            try
            {
                using var doc = JsonDocument.Parse(mensaje.Contenido);
                var sobre = new SobreDeEvento(
                    mensaje.Id,
                    mensaje.Tipo,
                    mensaje.Origen,
                    mensaje.OcurridoEn,
                    mensaje.Correlacion,
                    doc.RootElement.Clone());

                foreach (var destino in destinos)
                {
                    using var respuesta = await cliente.PostAsJsonAsync(destino, sobre, Json, ct);
                    if (!respuesta.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException(
                            $"Destino '{destino}' devolvió {(int)respuesta.StatusCode} ({respuesta.StatusCode}).");
                    }
                }

                mensaje.ProcesadoEn = reloj.Ahora;
                mensaje.UltimoError = null;
                entregados++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                mensaje.UltimoError = ex.Message;
                logger.LogWarning(
                    ex,
                    "Fallo al despachar mensaje de outbox {MensajeId} ({Tipo}), intento {Intento}",
                    mensaje.Id,
                    mensaje.Tipo,
                    mensaje.Intentos);
            }
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return entregados;
    }

    public static IReadOnlyList<Uri> ResolverDestinos(IConfiguration configuracion)
    {
        var crudo = configuracion["EVENTOS_DESTINOS"] ?? configuracion["GestionDeBecas:EventosDestinos"];
        if (string.IsNullOrWhiteSpace(crudo))
            return [];

        var lista = new List<Uri>();
        foreach (var fragmento in crudo.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Uri.TryCreate(fragmento, UriKind.Absolute, out var uri))
                continue;

            if (string.IsNullOrEmpty(uri.AbsolutePath) || uri.AbsolutePath == "/")
            {
                var builder = new UriBuilder(uri) { Path = "/internos/eventos" };
                uri = builder.Uri;
            }

            lista.Add(uri);
        }

        return lista;
    }
}

/// <summary>Registra en Hangfire la tarea recurrente que despacha el outbox cuando Hangfire está habilitado.</summary>
internal sealed class ProgramadorDeOutboxHostedService(IRecurringJobManager recurringJobs) : IHostedService
{
    public const string IdTrabajoRecurrente = "gestion-becas-despachar-outbox";

    public Task StartAsync(CancellationToken cancellationToken)
    {
        recurringJobs.AddOrUpdate<DespachadorDeOutbox>(
            IdTrabajoRecurrente,
            d => d.DespacharPendientesAsync(CancellationToken.None),
            "*/15 * * * * *");

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
