using System.Text.Json;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Infrastructure.Mensajeria;

public sealed class TrabajoDeSuspensionesPendientes(IServiceScopeFactory scopes)
{
    public async Task Ejecutar(CancellationToken ct)
    {
        await using var lectura = scopes.CreateAsyncScope();
        var db = lectura.ServiceProvider.GetRequiredService<DesembolsosDbContext>();
        var disponibles = await (from p in db.Set<SuspensionPendienteFila>()
            join b in db.BecasParaPagos on p.BecaId equals b.BecaId
            where b.VersionFinanciera != null
            select p.Contenido).ToListAsync(ct);
        foreach (var contenido in disponibles)
        {
            await using var intento = scopes.CreateAsyncScope();
            var evento = JsonSerializer.Deserialize<AplicarSuspensionDeBeca>(contenido, OpcionesDeMensajeria.Json)!;
            var resultado = await intento.ServiceProvider.GetRequiredService<ISender>().Send(evento, ct);
            if (resultado.EsFallo)
                throw new InvalidOperationException(resultado.Error.Codigo);
        }
    }
}
