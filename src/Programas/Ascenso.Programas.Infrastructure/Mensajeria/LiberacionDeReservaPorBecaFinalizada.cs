using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Programas.Reservas;
using Ascenso.Programas.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

/// <summary>Libera el saldo pendiente de la reserva de una beca finalizada dentro de la transacción del receptor.</summary>
internal sealed class LiberacionDeReservaPorBecaFinalizada(
    string tipo, BecasDbContext db, IProgramaRepository programas, IReloj reloj, IPublisher publisher) : IManejadorDeEventoDeIntegracion
{
    internal static IReadOnlyList<string> Tipos { get; } = ["BecaRevocada", "BecaConcluida"];
    public string Tipo => tipo;

    public async Task ManejarAsync(JsonElement contenido, CancellationToken ct)
    {
        var becaId = contenido.GetProperty("becaId").GetGuid();
        var programaId = await db.Set<ReservaDePresupuesto>().AsNoTracking()
            .Where(r => r.Origen == OrigenDeReserva.Beca && r.OrigenId == becaId)
            .Select(r => (Guid?)r.ProgramaId)
            .Distinct()
            .SingleOrDefaultAsync(ct);
        if (programaId is null) return;

        var programa = await programas.ObtenerParaReservarAsync(programaId.Value, ct);
        if (programa is null) return;

        var ahora = reloj.Ahora;
        foreach (var reserva in programa.Reservas.Where(r => r.EstaVigente && r.CorrespondeABeca(becaId)).ToArray())
        {
            // El ID de la reserva identifica la liberación terminal, incluso si cambia el ID del mensaje.
            var liberacion = programa.Liberar(reserva.OrigenId, reserva.Id, ahora);
            if (liberacion.EsFallo) throw new InvalidOperationException(liberacion.Error.Codigo);
        }

        await PublicadorDeEventosDeDominio.PublicarAsync(publisher, UsuarioSistema.Instancia, programa,
            $"Liberación de presupuesto y cupo por {Tipo}.", ct);
    }
}
