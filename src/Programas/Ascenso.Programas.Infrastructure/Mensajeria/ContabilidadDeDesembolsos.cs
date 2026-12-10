using System.Text.Json;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Programas.Reservas;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Adapters;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

internal sealed class ContabilidadDeDesembolsos(string tipo, BecasDbContext db, IProgramaRepository programas,
    IPublisher publisher, PeriodosParaDesembolsosHttp periodos) : IManejadorDeEventoDeIntegracion
{
    private const string DesembolsoPagado = "DesembolsoPagado";
    private const string DesembolsoDevuelto = "DesembolsoDevuelto";
    internal static IReadOnlyList<string> Tipos { get; } = [DesembolsoPagado, DesembolsoDevuelto];

    public string Tipo => tipo;

    public Task ManejarAsync(JsonElement contenido, CancellationToken ct)
        => throw new InvalidOperationException("La contabilización requiere el sobre de integración.");

    public async Task ManejarSobreAsync(SobreDeEvento sobre, CancellationToken ct)
    {
        if (sobre.Origen != "Ascenso.Desembolsos")
            return;

        var contenido = sobre.Contenido;
        if (contenido.GetProperty("moneda").GetString() != "USD")
            throw new InvalidOperationException("La moneda del desembolso no corresponde a la del presupuesto.");

        var becaId = contenido.GetProperty("becaId").GetGuid();
        var desembolsoId = contenido.GetProperty("desembolsoId").GetGuid();
        Guid? periodo = null;
        if (contenido.TryGetProperty("periodoAcademicoId", out var periodoId) && periodoId.ValueKind != JsonValueKind.Null)
            periodo = periodoId.GetGuid();
        else if (contenido.TryGetProperty("periodo", out var codigo) && codigo.GetString() is { Length: > 0 } periodoCodigo)
            periodo = await periodos.ObtenerIdAsync(periodoCodigo, ct);

        var programaId = await db.Set<ReservaDePresupuesto>().AsNoTracking()
            .Where(r => (r.Origen == OrigenDeReserva.Beca && r.OrigenId == becaId)
                || (r.Origen == OrigenDeReserva.Renovacion && r.BecaDeRenovacionId == becaId))
            .Select(r => r.ProgramaId).Distinct().SingleOrDefaultAsync(ct);
        var programa = await programas.ObtenerParaReservarAsync(programaId, ct)
            ?? throw new InvalidOperationException("El desembolso no corresponde a una beca con reserva en Programas.");

        var reservas = programa.Reservas.Where(r => r.CorrespondeABeca(becaId));
        if (periodo is Guid id)
            reservas = reservas.Where(r => r.PeriodoAcademicoId == id);
        var reservaDelPago = programa.ReservaDelDesembolso(desembolsoId);
        if (reservaDelPago is Guid reservaExistente)
            reservas = reservas.Where(r => r.Id == reservaExistente);
        else if (Tipo == DesembolsoPagado && periodo.HasValue)
            reservas = reservas.Where(r => r.EstaVigente);
        var reserva = reservas.Single();
        var movimiento = Tipo == DesembolsoPagado
            ? programa.ImputarDesembolso(reserva.Id, contenido.GetProperty("monto").GetDecimal(), desembolsoId, sobre.OcurridoEn)
            : programa.RevertirDesembolso(desembolsoId, contenido.GetProperty("montoDevuelto").GetDecimal(),
                sobre.EventoId, sobre.OcurridoEn, reserva.Id);
        if (movimiento.EsFallo)
            throw new InvalidOperationException(movimiento.Error.Codigo);

        await PublicadorDeEventosDeDominio.PublicarAsync(publisher, UsuarioSistema.Instancia, programa,
            "Contabilización del desembolso de la beca.", ct);
    }
}
