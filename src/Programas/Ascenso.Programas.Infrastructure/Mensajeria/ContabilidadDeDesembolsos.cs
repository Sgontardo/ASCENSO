using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Programas.Reservas;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Adapters;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

/// <summary>
/// Contabiliza en la reserva de la beca los pagos y devoluciones que confirma Desembolsos. Un movimiento que Programas
/// no puede asentar nunca (pago posterior al cierre o sin reserva, otra moneda, periodo inexistente, devolución de un pago no
/// asentado) se confirma al emisor sin tocar los saldos y queda en la bitácora como
/// <see cref="EventoDeConciliacion"/>. Solo los fallos transitorios (base de datos, Calendario caído) se propagan
/// para que el outbox de Desembolsos reintente.
/// </summary>
internal sealed class ContabilidadDeDesembolsos(string tipo, BecasDbContext db, IProgramaRepository programas,
    IPublisher publisher, PeriodosParaDesembolsosHttp periodos, IBitacora bitacora, IReloj reloj,
    ILogger<ContabilidadDeDesembolsos> logger) : IManejadorDeEventoDeIntegracion
{
    private const string DesembolsoCancelado = "DesembolsoCancelado";
    private const string DesembolsoPagado = "DesembolsoPagado";
    private const string DesembolsoDevuelto = "DesembolsoDevuelto";
    internal const string EventoDeConciliacion = "DesembolsoPendienteDeConciliacion";
    internal static IReadOnlyList<string> Tipos { get; } = [DesembolsoPagado, DesembolsoDevuelto, DesembolsoCancelado];

    public string Tipo => tipo;

    public Task ManejarAsync(JsonElement contenido, CancellationToken ct)
        => throw new InvalidOperationException("La contabilización requiere el sobre de integración.");

    public async Task ManejarSobreAsync(SobreDeEvento sobre, CancellationToken ct)
    {
        if (sobre.Origen != "Ascenso.Desembolsos")
            return;

        var contenido = sobre.Contenido;
        if (Tipo == DesembolsoCancelado && (!contenido.TryGetProperty("causa", out var causa) ||
            causa.ValueKind != JsonValueKind.String || causa.GetString() != "PeriodoCerrado")) return;
        var becaId = contenido.GetProperty("becaId").GetGuid();
        var desembolsoId = contenido.GetProperty("desembolsoId").GetGuid();
        var monto = contenido.GetProperty(Tipo == DesembolsoDevuelto ? "montoDevuelto" : "monto").GetDecimal();
        var moneda = contenido.TryGetProperty("moneda", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
        var movimiento = new Movimiento(sobre, becaId, desembolsoId, monto, moneda);

        if (moneda != "USD")
        {
            await ConciliarAsync(movimiento, null, $"La moneda {moneda ?? "(vacía)"} no corresponde a la del presupuesto (USD).", ct);
            return;
        }

        Guid? periodo = null;
        if (contenido.TryGetProperty("periodoAcademicoId", out var periodoId) && periodoId.ValueKind != JsonValueKind.Null)
            periodo = periodoId.GetGuid();
        else if (contenido.TryGetProperty("periodo", out var codigo) && codigo.GetString() is { Length: > 0 } periodoCodigo)
        {
            periodo = await periodos.ObtenerIdAsync(periodoCodigo, ct);
            if (periodo is null)
            {
                await ConciliarAsync(movimiento, null, $"El periodo {periodoCodigo} no existe en el calendario académico.", ct);
                return;
            }
        }

        if (Tipo == DesembolsoCancelado && (periodo is null || periodo == Guid.Empty))
        {
            await ConciliarAsync(movimiento, null, "Falta el periodo del desembolso cancelado.", ct);
            return;
        }

        var programaId = await db.Set<ReservaDePresupuesto>().AsNoTracking()
            .Where(r => (r.Origen == OrigenDeReserva.Beca && r.OrigenId == becaId)
                || (r.Origen == OrigenDeReserva.Renovacion && r.BecaDeRenovacionId == becaId))
            .Select(r => r.ProgramaId).Distinct().ToListAsync(ct);
        var programa = programaId.Count == 1 ? await programas.ObtenerParaReservarAsync(programaId[0], ct) : null;
        if (programa is null)
        {
            await ConciliarAsync(movimiento, null, "La beca no tiene una reserva identificable en Programas.", ct);
            return;
        }

        var reservas = programa.Reservas.Where(r => r.CorrespondeABeca(becaId));
        if (periodo is Guid id)
            reservas = reservas.Where(r => r.PeriodoAcademicoId == id);
        var reservaDelPago = programa.ReservaDelDesembolso(desembolsoId);
        if (reservaDelPago is Guid reservaExistente)
            reservas = reservas.Where(r => r.Id == reservaExistente);
        else if (Tipo == DesembolsoPagado && periodo.HasValue)
            reservas = reservas.Where(r => r.EstaVigente || r.OperacionDeLiberacionId == r.Id);
        var candidatas = reservas.ToList();
        if (candidatas.Count != 1)
        {
            await ConciliarAsync(movimiento, programa.Id, candidatas.Count == 0
                ? "No hay una reserva aplicable al movimiento (la beca pudo haber finalizado)."
                : "Hay varias reservas aplicables y el movimiento no identifica el periodo.", ct);
            return;
        }

        var reserva = candidatas[0];
        // Desembolsos fecha el sobre al guardar el outbox. El contenido lleva la confirmación bancaria.
        var confirmadoEn = Tipo == DesembolsoPagado && contenido.TryGetProperty("ocurridoEn", out var fecha)
            ? fecha.GetDateTimeOffset().ToUniversalTime() : sobre.OcurridoEn.ToUniversalTime();
        var resultado = Tipo == DesembolsoCancelado
            ? programa.LiberarPorPeriodoCerrado(reserva.Id, desembolsoId, monto, sobre.OcurridoEn)
            : Tipo == DesembolsoPagado
            ? programa.ImputarDesembolso(reserva.Id, monto, desembolsoId, confirmadoEn)
            : programa.RevertirDesembolso(desembolsoId, monto, sobre.EventoId, sobre.OcurridoEn, reserva.Id);
        if (resultado.EsFallo)
        {
            await ConciliarAsync(movimiento, programa.Id, $"{resultado.Error.Codigo}: {resultado.Error.Descripcion}", ct);
            return;
        }

        await PublicadorDeEventosDeDominio.PublicarAsync(publisher, UsuarioSistema.Instancia, programa,
            "Contabilización del desembolso de la beca.", ct);
    }

    private async Task ConciliarAsync(Movimiento movimiento, Guid? programaId, string motivo, CancellationToken ct)
    {
        logger.LogWarning("[{Correlacion}] {Tipo} {DesembolsoId} de la beca {BecaId} queda pendiente de conciliación: {Motivo}",
            movimiento.Sobre.Correlacion, Tipo, movimiento.DesembolsoId, movimiento.BecaId, motivo);
        await bitacora.RegistrarAsync(new BitacoraEntry(EventoDeConciliacion, UsuarioSistema.Instancia.UsuarioId,
            UsuarioSistema.Rol, reloj.Ahora, programaId ?? movimiento.BecaId, motivo, new
            {
                movimiento.Sobre.EventoId,
                Tipo,
                movimiento.BecaId,
                movimiento.DesembolsoId,
                movimiento.Monto,
                movimiento.Moneda,
                ProgramaId = programaId
            }), ct);
    }

    private sealed record Movimiento(SobreDeEvento Sobre, Guid BecaId, Guid DesembolsoId, decimal Monto, string? Moneda);
}
