using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Infrastructure.Trabajos;

public sealed class AbrirYCerrarCiclosJob(IServiceScopeFactory scopes, IReloj reloj)
{
    public const string Id = "abrir-y-cerrar-ciclos";

    public async Task EjecutarAsync(CancellationToken cancellationToken = default)
    {
        await using var lectura = scopes.CreateAsyncScope();
        var ciclos = lectura.ServiceProvider.GetRequiredService<IRepositorioDeCiclos>();
        var pendientes = await ciclos.ObtenerPendientesAsync(reloj.AhoraUtc, cancellationToken);

        foreach (var cicloId in pendientes)
        {
            await using var scope = scopes.CreateAsyncScope();
            try
            {
                await scope.ServiceProvider.GetRequiredService<ISender>()
                    .Send(new SincronizarEstadoCicloCommand(cicloId), cancellationToken);
            }
            catch (ExcepcionDeReglaDeNegocioEnPersistencia ex) when (ex.Error.Codigo == "Ciclo.Concurrencia")
            {
                // La siguiente ejecución vuelve a revisar los ciclos tras una actualización concurrente.
            }
        }

        var cierres = lectura.ServiceProvider.GetRequiredService<IPersistenciaDeCierre>();
        var cola = lectura.ServiceProvider.GetRequiredService<IColaDeCierres>();
        foreach (var cicloId in await cierres.CiclosPendientesAsync(cancellationToken))
            cola.Encolar(cicloId);
    }
}
