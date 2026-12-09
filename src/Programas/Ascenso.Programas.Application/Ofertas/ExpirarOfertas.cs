using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Ofertas.Events;
using MediatR;

namespace Ascenso.Programas.Application.Ofertas;

/// <summary>
/// HU-36 (actor Sistema): expira las ofertas que siguen Emitidas con la fecha límite vencida y libera su reserva. Una
/// transacción por oferta: una falla o un choque con una respuesta simultánea no detiene a las demás, y si el proceso
/// se interrumpe la siguiente corrida retoma las que siguen Emitidas (FA-3).
/// </summary>
public sealed class ExpiracionDeOfertas
{
    private const string Justificacion = "Expiración automática de la oferta no respondida (HU-36).";

    private readonly IOfertaRepository _ofertas;
    private readonly IProgramaRepository _programas;
    private readonly IUnitOfWork _uow;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public ExpiracionDeOfertas(IOfertaRepository ofertas, IProgramaRepository programas, IUnitOfWork uow, IReloj reloj, IPublisher publisher)
    {
        _ofertas = ofertas;
        _programas = programas;
        _uow = uow;
        _reloj = reloj;
        _publisher = publisher;
    }

    /// <summary>Devuelve cuántas ofertas expiraron en esta corrida.</summary>
    public async Task<int> ExpirarVencidasAsync(CancellationToken ct)
    {
        var ahora = _reloj.Ahora;
        var expiradas = 0;
        foreach (var id in await _ofertas.ObtenerIdsEmitidasVencidasAsync(ahora, ct))
        {
            await using var tx = await _uow.BeginAsync(ct);
            var oferta = await _ofertas.ObtenerPorIdAsync(id, ct);
            if (oferta is null || oferta.Expirar(ahora).EsFallo) continue;                         // FA-1, CA-36.3

            // HU-33 FA-4 con el programa bloqueado; idempotente por oferta (CA-36.4).
            var programa = await _programas.ObtenerParaReservarAsync(oferta.ProgramaId, ct);
            var liberacion = programa?.Liberar(oferta.Id, oferta.Id, ahora);
            var montoLiberado = liberacion is { EsExito: true } ? liberacion.Valor : 0m;

            await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, UsuarioSistema.Instancia, oferta, Justificacion, ct,
                evento => evento is OfertaExpirada expiracion ? expiracion with { MontoLiberado = montoLiberado } : evento);
            if (programa is not null)
                await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, UsuarioSistema.Instancia, programa, Justificacion, ct);

            try
            {
                await _uow.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                expiradas++;
            }
            catch (ConflictoDeConcurrenciaException)
            {
                // Una respuesta se confirmó al mismo tiempo: gana la que llegó primero.
                await tx.RollbackAsync(ct);
            }
        }

        return expiradas;
    }
}

public sealed class OfertaExpiradaBitacoraHandler(IBitacora bitacora) : INotificationHandler<DomainEventNotification<OfertaExpirada>>
{
    public Task Handle(DomainEventNotification<OfertaExpirada> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        return bitacora.RegistrarAsync(new BitacoraEntry(nameof(OfertaExpirada), n.ActorId, n.ActorRol, e.OcurridoEn, e.OfertaId, n.Justificacion,
            new { e.ProgramaId, e.PostulacionId, e.FechaLimiteDeRespuesta }), ct);
    }
}
