using System.Text.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Infrastructure.Mensajeria;

/// <summary>
/// Avisos que deben salir aunque el comando se rechace (HU-42 FA-3). Usa su propio scope, es decir su propio
/// DbContext y su propia conexión: TransaccionBehavior revierte el del comando. Solo escribe en el outbox,
/// sin bitácora: no es una decisión sobre el calendario.
/// </summary>
public sealed class AvisosAlBecario : IAvisosAlBecario
{
    private readonly IServiceScopeFactory _alcances;
    private readonly IReloj _reloj;

    public AvisosAlBecario(IServiceScopeFactory alcances, IReloj reloj)
    {
        _alcances = alcances;
        _reloj = reloj;
    }

    public async Task SolicitarRegistroDeDatosDePagoAsync(BecaId becaId, BecarioId becarioId, CancellationToken ct)
    {
        var ahora = _reloj.Ahora;
        var evento = new BecarioDebeRegistrarDatosDePago(becaId, becarioId, ahora);

        await using var alcance = _alcances.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<DesembolsosDbContext>();
        db.Outbox.Add(new OutboxFila
        {
            Id = evento.EventoId,
            TipoEvento = nameof(BecarioDebeRegistrarDatosDePago),
            PayloadJson = JsonSerializer.Serialize(evento, evento.GetType(), OpcionesDeMensajeria.Json),
            CreadoEn = ahora
        });
        await db.SaveChangesAsync(ct); // una sola sentencia: se confirma sola
    }
}
