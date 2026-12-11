using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

public sealed class ConciliacionDePagosRepository : IConciliacionDePagosRepository
{
    private readonly DesembolsosDbContext _db;
    private readonly RegistroDeAgregados _registro;

    public ConciliacionDePagosRepository(DesembolsosDbContext db, RegistroDeAgregados registro)
    {
        _db = db;
        _registro = registro;
    }

    public async Task<IReadOnlyList<PagoConfirmado>> ObtenerPagosConfirmadosAsync(
        BecaId becaId, CancellationToken ct)
    {
        var pagado = EstadoDesembolso.Pagado.ToString();
        var filas = await (
                from d in _db.Desembolsos.AsNoTracking()
                join c in _db.Calendarios.AsNoTracking() on d.CalendarioId equals c.CalendarioId
                where c.BecaId == becaId.Valor && d.Estado == pagado && d.ConfirmadoEn != null
                orderby d.ConfirmadoEn
                select new
                {
                    d.DesembolsoId,
                    c.BecarioId,
                    d.Monto,
                    Moneda = d.PagoMoneda ?? c.Moneda,
                    ConfirmadoEn = d.ConfirmadoEn!.Value
                })
            .ToListAsync(ct);

        return filas
            .Select(f => new PagoConfirmado(
                new DesembolsoId(f.DesembolsoId),
                new BecarioId(f.BecarioId),
                Dinero.Crear(f.Monto, f.Moneda).Valor,
                f.ConfirmadoEn))
            .ToList();
    }

    public Task<bool> ExisteParaDesembolsoAsync(DesembolsoId desembolsoId, CancellationToken ct) =>
        _db.ConciliacionesDePago.AsNoTracking().AnyAsync(x => x.DesembolsoId == desembolsoId.Valor, ct);

    public Task AgregarAsync(ConciliacionDePago conciliacion, CancellationToken ct)
    {
        _db.ConciliacionesDePago.Add(new ConciliacionDePagoFila
        {
            Id = conciliacion.Id,
            BecaId = conciliacion.BecaId.Valor,
            BecarioId = conciliacion.BecarioId.Valor,
            DesembolsoId = conciliacion.DesembolsoId.Valor,
            Monto = conciliacion.Monto.Monto,
            Moneda = conciliacion.Monto.Moneda,
            EstadoDeLaBeca = conciliacion.EstadoDeLaBeca.ToString(),
            InstanteDelCambio = conciliacion.InstanteDelCambio.ToUniversalTime(),
            ConfirmadoEn = conciliacion.ConfirmadoEn,
            DetectadaEn = conciliacion.DetectadaEn,
            Pendiente = conciliacion.Pendiente
        });
        _registro.Anotar(conciliacion);
        return Task.CompletedTask;
    }
}
