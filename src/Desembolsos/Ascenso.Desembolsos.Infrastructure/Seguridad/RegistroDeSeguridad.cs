using System.Diagnostics;
using System.Text.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Seguridad;

/// <summary>
/// Escribe en la bitácora con un DbContext PROPIO (otra conexión, otra transacción): el rollback de
/// TransaccionBehavior sobre el contexto scoped no lo alcanza. Solo guarda proposito/motivo; nunca el
/// número de cuenta ni el código ingresado. Si falla, la excepción sube: sin rastro no hay operación.
/// </summary>
public sealed class RegistroDeSeguridad : IRegistroDeSeguridad
{
    private readonly DbContextOptions<DesembolsosDbContext> _opciones;
    private readonly IReloj _reloj;

    public RegistroDeSeguridad(DbContextOptions<DesembolsosDbContext> opciones, IReloj reloj)
    {
        _opciones = opciones;
        _reloj = reloj;
    }

    public Task RegistrarCodigoEnviadoAsync(
        BecarioId becarioId, UsuarioId actorId, string actorRol, string proposito, CancellationToken ct) =>
        EscribirAsync("CodigoDeVerificacionEnviado", becarioId, actorId, actorRol, new { proposito }, ct);

    public Task RegistrarVerificacionFallidaAsync(
        BecarioId becarioId, UsuarioId actorId, string actorRol, string motivo, CancellationToken ct) =>
        EscribirAsync("VerificacionFallida", becarioId, actorId, actorRol, new { motivo }, ct);

    private async Task EscribirAsync(
        string evento, BecarioId becarioId, UsuarioId actorId, string actorRol, object datos, CancellationToken ct)
    {
        await using var db = new DesembolsosDbContext(_opciones);
        db.Bitacora.Add(new BitacoraFila
        {
            Id = Guid.NewGuid(),
            Evento = evento,
            ActorId = actorId.Valor,
            ActorRol = actorRol,
            BecarioId = becarioId.Valor,
            DatosJson = JsonSerializer.Serialize(datos),
            OcurridoEn = _reloj.Ahora,
            CorrelacionId = Activity.Current?.Id ?? Guid.NewGuid().ToString("N")
        });
        await db.SaveChangesAsync(ct);
    }
}
