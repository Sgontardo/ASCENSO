using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Domain.Ciclos;
using MediatR;

namespace Ascenso.Postulaciones.Infrastructure.Trabajos;

public sealed class AbrirYCerrarCiclosJob(
    IRepositorioDeCiclos ciclos,
    IReloj reloj,
    ISender sender)
{
    public async Task EjecutarAsync(CancellationToken cancellationToken = default)
    {
        var ahora = reloj.AhoraUtc;
        var pendientes = await ciclos.ObtenerParaAbrirOCerrarAsync(ahora, cancellationToken);

        foreach (var ciclo in pendientes)
        {
            if (ciclo.Estado == EstadoCiclo.Programado && ciclo.Ventana.Apertura <= ahora)
                await sender.Send(new AbrirCicloCommand(ciclo.Id), cancellationToken);
            else if (ciclo.Estado == EstadoCiclo.Abierto && ciclo.Ventana.Cierre <= ahora)
                await sender.Send(new CerrarCicloCommand(ciclo.Id), cancellationToken);
        }
    }
}
