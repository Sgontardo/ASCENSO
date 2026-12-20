using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Consultas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Renovaciones;

public sealed class GestionarReservaDeRenovacion(IIntentosDeReserva intentos, IReservaDeRenovacion programas,
    IBecaRepository becas, IUnidadDeTrabajo unidad, IReloj reloj)
{
    public static TimeSpan Espera(int numero) => TimeSpan.FromMinutes(numero switch
    {
        1 => 1, 2 => 5, 3 => 15, 4 => 30, _ => 60
    });

    public async Task EjecutarAsync(Guid id, CancellationToken ct)
    {
        var intento = await intentos.ReclamarAsync(id, reloj.Ahora, ct);
        if (intento == null) return;
        RespuestaDeReserva respuesta;
        try
        {
            respuesta = await programas.EjecutarAsync(intento, intento.Numero > 1, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException or IOException)
        {
            respuesta = new(null, "Resultado desconocido", true);
        }
        if (respuesta.Incidencia != null)
        {
            await intentos.AplazarAsync(intento, respuesta.Incidencia,
                respuesta.Reintentar ? reloj.Ahora + Espera(intento.Numero) : null, ct);
            return;
        }

        await unidad.IniciarTransaccionAsync(ct);
        try
        {
            var beca = await becas.ObtenerPorIdConBloqueoAsync(new BecaId(intento.BecaId), ct);
            var r = beca?.BuscarRenovacion(id);
            if (beca == null || r == null || r.Resultado != ResultadoDeReserva.ReservaSolicitada) return;
            var decision = ContextoDeDecision.Crear(id, "Sistema", reloj.Ahora, "Resultado de reserva de renovación").Valor;
            var resultado = beca.RegistrarResultadoDeReserva(id, respuesta.ReservaId, decision);
            if (resultado.EsFallo) throw new InvalidOperationException(resultado.Error.Mensaje);
            await becas.GuardarAsync(beca, ct);
            await unidad.ConfirmarAsync(ct);
        }
        finally { await unidad.RevertirAsync(CancellationToken.None); }
    }
}
