using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.ListasDeEspera;
using Ascenso.Evaluacion.Application.ListasDeEspera.Vencimiento;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Infrastructure.Mensajeria;

/// <summary>
/// Ejecuta el cierre de una lista vencida en un alcance propio, como actor Sistema: cada ciclo tiene su
/// transacción independiente, de modo que una falla parcial no revierte los ciclos ya cerrados (HU-25 FA-3, RD-110).
/// </summary>
internal sealed class EjecutorDeCierreDeListaDeEspera(IServiceScopeFactory alcances)
    : IEjecutorDeCierreDeListaDeEspera
{
    public async Task<Result<ResultadoDeCierreDeListaDto>> EjecutarAsync(
        Guid cicloId, CancellationToken ct = default)
    {
        await using var alcance = alcances.CreateAsyncScope();
        var sp = alcance.ServiceProvider;
        sp.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema(Guid.NewGuid().ToString("N"));
        return await sp.GetRequiredService<ISender>().Send(new CerrarListaDeEsperaVencida(cicloId), ct);
    }
}
