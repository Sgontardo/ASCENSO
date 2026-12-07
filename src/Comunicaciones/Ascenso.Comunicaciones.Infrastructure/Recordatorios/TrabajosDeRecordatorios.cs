using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Infrastructure.Contexto;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Hangfire;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Comunicaciones.Infrastructure.Recordatorios;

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
            pendientes = await alcance.ServiceProvider.GetRequiredService<ILecturaDePlazos>().PendientesAsync(ahora, ct);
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
