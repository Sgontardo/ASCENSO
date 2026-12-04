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

/// <summary>HU-33 FA-4: libera la reserva de la beca dentro de la transacción del receptor.</summary>
public sealed class LiberacionDeReservaPorBecaRevocada(
    BecasDbContext db, IProgramaRepository programas, IReloj reloj, IPublisher publisher) : IManejadorDeEventoDeIntegracion
{
    public string Tipo => "BecaRevocada";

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

        // La revocación es definitiva. La beca identifica la operación aunque cambie el ID del mensaje.
        var liberacion = programa.Liberar(becaId, becaId, reloj.Ahora);
        if (liberacion.EsFallo) return;

        await PublicadorDeEventosDeDominio.PublicarAsync(publisher, UsuarioSistema.Instancia, programa,
            "Liberación de presupuesto y cupo por revocación de la beca (HU-33 FA-4).", ct);
    }
}
