using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Application.Pausas;

public sealed class ProcesarInicioDePausas(IBecaRepository repo, IUnidadDeTrabajo unidad,
    IRegistroDeEventosProcesados avances, IReloj reloj, TimeZoneInfo zona)
{
    public async Task Procesar(Guid solicitud, Guid beca, CancellationToken ct)
    {
        await unidad.IniciarTransaccionAsync(ct);
        try
        {
            var b = await repo.ObtenerPorIdConBloqueoAsync(new BecaId(beca), ct);
            var p = b?.SolicitudesDePausa.SingleOrDefault(x => x.Id == solicitud);
            if (b == null || p == null || p.AplicadaEn != null || p.NoAplicableEn != null) return;
            var ahora = TimeZoneInfo.ConvertTime(reloj.Ahora, zona);
            var hoy = DateOnly.FromDateTime(ahora.Date);
            var clave = $"InicioDePausa:{hoy:yyyyMMdd}";
            if (await avances.YaFueProcesadoAsync(solicitud, clave, ct)) return;
            var contexto = ContextoDeDecision.Crear(beca, "Sistema", ahora, Beca.MotivoOperativo).Valor;
            var resultado = b.AplicarPausa(solicitud, hoy, contexto);
            if (resultado.EsFallo) throw new InvalidOperationException(resultado.Error.Codigo);
            await repo.GuardarAsync(b, ct);
            await avances.MarcarProcesadoAsync(solicitud, clave, ahora.ToUniversalTime(), ct);
            await unidad.ConfirmarAsync(ct);
        }
        finally { await unidad.RevertirAsync(CancellationToken.None); }
    }
}
