using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Infrastructure.Contexto;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Hangfire;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace Ascenso.Comunicaciones.Infrastructure.Recordatorios;

/// <summary>
/// Proyección local de becas vigentes para plazos: marca Vigente=true ante otorgamiento/activación/renovación/
/// reactivación/suspensión y Vigente=false ante revocación/conclusión (idempotente). Se registra antes de
/// <see cref="AplicarPlazosAlRecibirEvento"/> para que una revocación no deje la beca vigente en la misma pasada.
/// </summary>
public sealed class ProyeccionDeBecasParaPlazos : IManejadorDeEventoRecibido
{
    private static readonly HashSet<string> Vigentes = new(StringComparer.Ordinal)
    {
        "OfertaAceptada", "BecaOtorgada", "BecaActivada", "BecaRenovada", "BecaReactivada", "BecaSuspendida"
    };

    private static readonly HashSet<string> NoVigentes = new(StringComparer.Ordinal)
    {
        "BecaRevocada", "BecaConcluida"
    };

    private readonly ComunicacionesDbContext _db;

    public ProyeccionDeBecasParaPlazos(ComunicacionesDbContext db) => _db = db;

    public bool Atiende(string tipo) => Vigentes.Contains(tipo) || NoVigentes.Contains(tipo);

    public async Task<Result> ManejarAsync(EventoRecibidoParaProcesar evento, CancellationToken ct)
    {
        var contenido = evento.Contenido;
        var becaId = Id(contenido, "becaId");
        if (becaId is null)
            return Error.Validacion($"El evento {evento.Tipo} no trae becaId para la proyección de becas vigentes.");
        var fila = await _db.Set<BecaVigenteParaPlazos>().FindAsync(new object[] { becaId.Value }, ct);

        if (Vigentes.Contains(evento.Tipo))
        {
            var becarioId = Id(contenido, "becarioId");
            var programaId = Id(contenido, "programaId");
            if (becarioId is null || programaId is null)
                return Error.Validacion(
                    $"El evento {evento.Tipo} no trae becarioId y programaId para la proyección de becas vigentes.");
            if (fila is null)
            {
                fila = new BecaVigenteParaPlazos { BecaId = becaId.Value };
                _db.Add(fila);
            }
            fila.BecarioId = becarioId.Value;
            fila.ProgramaId = programaId.Value;
            fila.Vigente = true;
        }
        else if (fila is not null)
        {
            fila.Vigente = false;
        }

        await _db.SaveChangesAsync(ct);
        return Result.Exito();
    }

    private static Guid? Id(JsonElement contenido, string nombre)
    {
        if (contenido.ValueKind != JsonValueKind.Object || !contenido.TryGetProperty(nombre, out var valor)) return null;
        if (valor.ValueKind == JsonValueKind.Object
            && (valor.TryGetProperty("valor", out var interno) || valor.TryGetProperty("value", out interno)))
            valor = interno;
        return valor.ValueKind == JsonValueKind.String && Guid.TryParse(valor.GetString(), out var id) && id != Guid.Empty
            ? id : null;
    }
}

/// <summary>Los eventos que abren, cumplen o anulan plazos llegan por la misma bandeja que los hitos.</summary>
internal sealed class AplicarPlazosAlRecibirEvento : IManejadorDeEventoRecibido
{
    private readonly CatalogoDePlazos _catalogo;
    private readonly ISender _sender;

    public AplicarPlazosAlRecibirEvento(CatalogoDePlazos catalogo, ISender sender)
    {
        _catalogo = catalogo;
        _sender = sender;
    }

    public bool Atiende(string tipo) => _catalogo.Conoce(tipo);

    public async Task<Result> ManejarAsync(EventoRecibidoParaProcesar evento, CancellationToken ct)
    {
        var resultado = await _sender.Send(new AplicarEventoDePlazos(evento.EventoId, evento.Tipo, evento.Contenido), ct);
        return resultado.EsExito ? Result.Exito() : resultado.Error;
    }
}

/// <summary>
/// Proceso diario de la HU-63 (07:00 de la Fundación por defecto, <c>Recordatorios:Cron</c>): recorre los plazos
/// Pendientes y recuerda los que tocan hoy. Cada plazo va en su propia transacción; si el proceso se corta, al
/// reanudarse no repite lo ya enviado (FA-4).
/// </summary>
public sealed class TrabajoEnviarRecordatoriosDelDia
{
    public const string Id = "comunicaciones-recordatorios-del-dia";
    public const string ClaveCron = "Recordatorios:Cron";
    public const string CronPorDefecto = "0 7 * * *";

    private readonly IServiceScopeFactory _alcances;
    private readonly ILogger<TrabajoEnviarRecordatoriosDelDia> _logger;

    public TrabajoEnviarRecordatoriosDelDia(IServiceScopeFactory alcances, ILogger<TrabajoEnviarRecordatoriosDelDia> logger)
    {
        _alcances = alcances;
        _logger = logger;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 3600)]
    public Task Ejecutar() => EnviarRecordatoriosDelDia();

    /// <summary>Devuelve cuántos recordatorios creó.</summary>
    public async Task<int> EnviarRecordatoriosDelDia(CancellationToken ct = default)
    {
        IReadOnlyList<PlazoId> pendientes;
        await using (var alcance = _alcances.CreateAsyncScope())
        {
            var ahora = alcance.ServiceProvider.GetRequiredService<IReloj>().Ahora;
            pendientes = await alcance.ServiceProvider.GetRequiredService<ILecturaDePlazos>().PendientesAsync(ahora, delComite: false, ct);
        }

        var enviados = 0;
        foreach (var id in pendientes)
        {
            await using var alcance = _alcances.CreateAsyncScope();
            alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema();
            var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>().Send(new RecordarPlazo(id.Valor), ct);
            if (resultado.EsFallo)
                _logger.LogWarning("No se pudo recordar el plazo {PlazoId}: {Error}", id, resultado.Error);
            else if (resultado.Valor)
                enviados++;
        }
        return enviados;
    }
}

/// <summary>
/// Comité (HU-64): cada minuto envía los avisos agrupados de los lotes de asignación ya cerrados y recuerda los
/// pendientes según las horas de antelación del programa (72 y 24 por defecto; la última es urgente).
/// </summary>
public sealed class TrabajoAvisosYRecordatoriosDelComite
{
    public const string Id = "comunicaciones-avisos-y-recordatorios-del-comite";

    private readonly IServiceScopeFactory _alcances;
    private readonly ILogger<TrabajoAvisosYRecordatoriosDelComite> _logger;

    public TrabajoAvisosYRecordatoriosDelComite(IServiceScopeFactory alcances, ILogger<TrabajoAvisosYRecordatoriosDelComite> logger)
    {
        _alcances = alcances;
        _logger = logger;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public Task Ejecutar() => Procesar();

    /// <summary>Devuelve cuántos avisos y recordatorios creó.</summary>
    public async Task<(int Avisos, int Recordatorios)> Procesar(CancellationToken ct = default)
    {
        IReadOnlyList<PlazoId> conAviso, pendientes;
        await using (var alcance = _alcances.CreateAsyncScope())
        {
            var lectura = alcance.ServiceProvider.GetRequiredService<ILecturaDePlazos>();
            var ahora = alcance.ServiceProvider.GetRequiredService<IReloj>().Ahora;
            conAviso = await lectura.ConAvisoPendienteAsync(ct);
            pendientes = await lectura.PendientesAsync(ahora, delComite: true, ct);
        }

        var avisos = 0;
        foreach (var id in conAviso)
            if (await Enviar(new AvisarAsignacionesAlComite(id.Valor), id, ct))
                avisos++;
        var recordatorios = 0;
        foreach (var id in pendientes)
            if (await Enviar(new RecordarAlComite(id.Valor), id, ct))
                recordatorios++;
        return (avisos, recordatorios);
    }

    private async Task<bool> Enviar(IRequest<Result<bool>> comando, PlazoId id, CancellationToken ct)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema();
        var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>().Send(comando, ct);
        if (resultado.EsFallo)
            _logger.LogWarning("No se pudo avisar o recordar al comité el plazo {PlazoId}: {Error}", id, resultado.Error);
        return resultado.EsExito && resultado.Valor;
    }
}
