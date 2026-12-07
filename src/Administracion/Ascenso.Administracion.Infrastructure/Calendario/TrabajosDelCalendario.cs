using Ascenso.Administracion.Application.Calendario;
using Ascenso.Administracion.Infrastructure.Contexto;
using Hangfire;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Administracion.Infrastructure.Calendario;

/// <summary>Trabajo diario (00:05 hora de la Fundación) que cambia el periodo actual al llegar su fecha (CA-78.3).</summary>
public sealed class TrabajoCambiarPeriodoSegunFecha
{
    public const string Id = "administracion-cambiar-periodo-segun-fecha";

    private readonly IServiceScopeFactory _alcances;
    private readonly ILogger<TrabajoCambiarPeriodoSegunFecha> _logger;

    public TrabajoCambiarPeriodoSegunFecha(IServiceScopeFactory alcances, ILogger<TrabajoCambiarPeriodoSegunFecha> logger)
    {
        _alcances = alcances;
        _logger = logger;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public async Task Ejecutar(CancellationToken ct)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema();
        var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>().Send(new CambiarPeriodoSegunFecha(), ct);
        if (resultado.EsFallo)
            throw new InvalidOperationException($"No se pudo cambiar el periodo actual: {resultado.Error}");
        if (resultado.Valor)
            _logger.LogInformation("El periodo actual cambió según la fecha de inicio");
    }
}

/// <summary>Trabajo diario que avisa a la Dirección si falta el periodo siguiente (HU-78 FA-6).</summary>
public sealed class TrabajoVerificarPeriodoSiguiente
{
    public const string Id = "administracion-verificar-periodo-siguiente";

    private readonly IServiceScopeFactory _alcances;

    public TrabajoVerificarPeriodoSiguiente(IServiceScopeFactory alcances) => _alcances = alcances;

    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public async Task Ejecutar(CancellationToken ct)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema();
        var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>().Send(new VerificarPeriodoSiguiente(), ct);
        if (resultado.EsFallo)
            throw new InvalidOperationException($"No se pudo verificar el periodo siguiente: {resultado.Error}");
    }
}
