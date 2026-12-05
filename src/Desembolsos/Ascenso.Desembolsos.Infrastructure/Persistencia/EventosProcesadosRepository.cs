using Ascenso.Desembolsos.Application.Abstracciones;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

public sealed class EventosProcesadosRepository : IEventosProcesados
{
    private readonly DesembolsosDbContext _db;
    private readonly IReloj _reloj;

    public EventosProcesadosRepository(DesembolsosDbContext db, IReloj reloj)
    {
        _db = db;
        _reloj = reloj;
    }

    public Task<bool> YaProcesadoAsync(string manejador, Guid eventoId, CancellationToken ct) =>
        _db.EventosProcesados.AsNoTracking().AnyAsync(e => e.Manejador == manejador && e.EventoId == eventoId, ct);

    /// <summary>Solo agrega al contexto: se guarda con la réplica en la transacción de la unidad de trabajo.</summary>
    public Task MarcarAsync(string manejador, Guid eventoId, CancellationToken ct)
    {
        _db.EventosProcesados.Add(new EventoProcesadoFila
        {
            Manejador = manejador, EventoId = eventoId, ProcesadoEn = _reloj.Ahora
        });
        return Task.CompletedTask;
    }
}
