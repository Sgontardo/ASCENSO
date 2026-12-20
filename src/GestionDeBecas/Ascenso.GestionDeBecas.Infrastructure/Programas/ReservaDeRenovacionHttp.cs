using System.Net;
using System.Net.Http.Json;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;

namespace Ascenso.GestionDeBecas.Infrastructure.Programas;

public sealed class ReservaDeRenovacionHttp(EmisionDeEnsayo cliente) : IReservaDeRenovacion
{
    private sealed record Reserva(Guid ReservaId, decimal Monto, Guid OrigenId, string? Origen, string? Estado, Guid PeriodoAcademicoId, decimal? Disponible);
    private sealed record Rechazo(string? Motivo, decimal? Disponible);

    public async Task<RespuestaDeReserva> EjecutarAsync(IntentoDeReserva i, bool recuperar, CancellationToken ct)
    {
        var ruta = $"/api/programas/{i.ProgramaId}/reservas";
        if (recuperar || !i.AdmiteReserva)
        {
            using var consulta = await cliente.EnviarRutaAsync(HttpMethod.Get, $"{ruta}/operaciones/{i.OperacionId}", null, ct);
            if (consulta.StatusCode == HttpStatusCode.OK)
            {
                var r = await consulta.Content.ReadFromJsonAsync<Reserva>(ct);
                return r is { Origen: "Renovacion", Estado: "Vigente" } && r.ReservaId != Guid.Empty &&
                       r.OrigenId == i.OrigenId && r.PeriodoAcademicoId == i.PeriodoId && r.Monto == i.Monto
                    ? new(r.ReservaId) : new(null, "Operación incompatible o liberada");
            }
            if (consulta.StatusCode != HttpStatusCode.NotFound) return ErrorHttp(consulta.StatusCode);
        }
        if (!i.AdmiteReserva) return new(null, "Beca no habilitada", true);

        using var respuesta = await cliente.EnviarRutaAsync(HttpMethod.Post, ruta, new
        {
            origen = "Renovacion", origenId = i.OrigenId, periodoAcademicoId = i.PeriodoId,
            i.Monto, i.OperacionId, becaDeRenovacionId = i.BecaId
        }, ct);
        if (respuesta.StatusCode == HttpStatusCode.Created)
        {
            var r = await respuesta.Content.ReadFromJsonAsync<Reserva>(ct);
            return r != null && r.ReservaId != Guid.Empty && r.Monto == i.Monto
                ? new(r.ReservaId, Disponible: r.Disponible) : new(null, "Respuesta incompleta", true);
        }
        if (respuesta.StatusCode == HttpStatusCode.UnprocessableEntity &&
            await respuesta.Content.ReadFromJsonAsync<Rechazo>(ct) is { Motivo: "PresupuestoInsuficiente" } rechazo)
            return new(null, Disponible: rechazo.Disponible);
        return ErrorHttp(respuesta.StatusCode);
    }

    private static RespuestaDeReserva ErrorHttp(HttpStatusCode codigo) =>
        new(null, $"Programas HTTP {(int)codigo}", (int)codigo is >= 500 or 408 or 409 or 429);
}
