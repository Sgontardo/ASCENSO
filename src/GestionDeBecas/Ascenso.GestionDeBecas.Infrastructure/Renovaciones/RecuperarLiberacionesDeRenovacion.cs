using System.Net.Http.Json;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Renovaciones;

public sealed class RecuperarLiberacionesDeRenovacion(GestionDeBecasDbContext db, EmisionDeEnsayo cliente, IReloj reloj)
    : ILiberarRenovacion
{
    private record Operacion(Guid OrigenId, string Origen, string Estado);
    private record Liberacion(decimal? MontoLiberado);
    private IQueryable<RenovacionFila> Pendientes(DateTimeOffset ahora) =>
        db.Renovaciones.Where(r => r.OperacionDeLiberacionId != null && r.LiberadaEn == null &&
            r.Estado != "Aprobada" && r.ProximaLiberacionEn <= ahora);

    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    [AutomaticRetry(Attempts = 0)]
    public async Task EjecutarAsync(CancellationToken ct)
    {
        var ids = await Pendientes(reloj.Ahora).OrderBy(r => r.ProximaLiberacionEn).Select(r => r.Id).Take(50).ToListAsync(ct);
        foreach (var id in ids) await IntentarAsync(id,ct);
    }

    public async Task IntentarAsync(Guid id, CancellationToken ct)
    {
        var ahora = reloj.Ahora.ToUniversalTime();
        // El vencimiento de la reclamación permite retomar el trabajo tras una caída.
        if (await Pendientes(ahora).Where(r => r.Id == id).ExecuteUpdateAsync(u => u
            .SetProperty(r => r.ProximaLiberacionEn,ahora.AddMinutes(3))
            .SetProperty(r => r.IntentosDeLiberacion,r => r.IntentosDeLiberacion + 1),ct) == 0) return;
        var op = await (from r in db.Renovaciones join b in db.Becas on r.BecaId equals b.Id
                        where r.Id == id select new { b.ProgramaId,r.OperacionDeLiberacionId,r.IntentosDeLiberacion,r.OperacionDeReservaId,r.ReservaId }).SingleAsync(ct);
        var fila = db.Renovaciones.Where(r => r.Id == id && r.IntentosDeLiberacion == op.IntentosDeLiberacion &&
            r.OperacionDeLiberacionId == op.OperacionDeLiberacionId && r.LiberadaEn == null);
        string error;
        try
        {
            var reservas = $"/api/programas/{op.ProgramaId}/reservas";
            if (op.ReservaId == null)
            {
                // Un 404 puede preceder al commit remoto. Mantener la conciliación, sin crear otra reserva.
                using var consulta = await cliente.EnviarRutaAsync(HttpMethod.Get,$"{reservas}/operaciones/{op.OperacionDeReservaId}",null,ct);
                consulta.EnsureSuccessStatusCode();
                var origen = await consulta.Content.ReadFromJsonAsync<Operacion>(ct);
                if (origen?.OrigenId != id || origen.Origen != "Renovacion")
                    throw new HttpRequestException("Origen presupuestario incompatible.");
            }
            var ruta = $"{reservas}/{id}/liberacion";
            using var respuesta = await cliente.EnviarRutaAsync(HttpMethod.Post,ruta,
                new { operacionId = op.OperacionDeLiberacionId, repetirMontoConfirmado = true },ct);
            if (respuesta.StatusCode == System.Net.HttpStatusCode.OK &&
                await respuesta.Content.ReadFromJsonAsync<Liberacion>(ct) is { MontoLiberado: >= 0 } resultado)
            {
                // Una solicitud suspendida podrá volver a reservar con otra operación al reactivarse.
                var siguiente = Guid.NewGuid();
                await fila.ExecuteUpdateAsync(u => u.SetProperty(r => r.LiberadaEn,ahora)
                    .SetProperty(r => r.ReservaId,(Guid?)null)
                    .SetProperty(r => r.ResultadoDeReserva,"SinReserva")
                    .SetProperty(r => r.ReservaEnProcesoHasta,(DateTimeOffset?)null)
                    .SetProperty(r => r.OperacionDeReservaId,r => r.Estado == "PendienteDeEvaluacion" ? siguiente : r.OperacionDeReservaId)
                    .SetProperty(r => r.MontoLiberado,resultado.MontoLiberado)
                    .SetProperty(r => r.ProximaLiberacionEn,(DateTimeOffset?)null)
                    .SetProperty(r => r.UltimoErrorDeLiberacion,(string?)null),ct);
                return;
            }
            error = $"Programas HTTP {(int)respuesta.StatusCode}";
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or IOException or
            OperationCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            error = "Resultado de liberación desconocido";
        }
        await fila.ExecuteUpdateAsync(u => u.SetProperty(r => r.UltimoErrorDeLiberacion,error)
            .SetProperty(r => r.ProximaLiberacionEn,ahora + GestionarReservaDeRenovacion.Espera(op.IntentosDeLiberacion)),ct);
    }
}
