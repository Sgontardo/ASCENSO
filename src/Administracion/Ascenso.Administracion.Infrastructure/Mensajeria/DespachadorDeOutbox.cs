using System.Reflection;
using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Infrastructure.Contexto;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Administracion.Infrastructure.Mensajeria;

/// <summary>
/// Entrega los mensajes pendientes del outbox: primero a los manejadores locales del servicio y luego a los
/// otros servicios. Cada mensaje se procesa en su propia transacción, actuando como el usuario del sistema.
/// La entrega es "al menos una vez": si algo falla se reintenta en la siguiente pasada y los consumidores
/// deduplican por <c>eventoId</c>.
/// </summary>
public sealed class DespachadorDeOutbox
{
    public const int MaximoDeIntentos = 10;

    private static readonly MethodInfo Manejar = typeof(DespachadorDeOutbox)
        .GetMethod(nameof(ManejarConTipo), BindingFlags.NonPublic | BindingFlags.Static)!;

    private readonly IServiceScopeFactory _alcances;
    private readonly ILogger<DespachadorDeOutbox> _logger;

    public DespachadorDeOutbox(IServiceScopeFactory alcances, ILogger<DespachadorDeOutbox> logger)
    {
        _alcances = alcances;
        _logger = logger;
    }

    public async Task<int> ProcesarPendientesAsync(int lote = 50, CancellationToken ct = default)
    {
        List<Guid> pendientes;
        await using (var alcance = _alcances.CreateAsyncScope())
        {
            pendientes = await alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>().Outbox
                .Where(o => o.ProcesadoEn == null && o.Intentos < MaximoDeIntentos)
                .OrderBy(o => o.OcurridoEn)
                .Take(lote)
                .Select(o => o.Id)
                .ToListAsync(ct);
        }

        var procesados = 0;
        foreach (var id in pendientes)
            if (await ProcesarAsync(id, ct))
                procesados++;

        return procesados;
    }

    public async Task<bool> ProcesarAsync(Guid mensajeId, CancellationToken ct = default)
    {
        try
        {
            await using var alcance = _alcances.CreateAsyncScope();
            var sp = alcance.ServiceProvider;
            var db = sp.GetRequiredService<AdministracionDbContext>();

            var mensaje = await db.Outbox.SingleOrDefaultAsync(o => o.Id == mensajeId, ct);
            if (mensaje is null || mensaje.ProcesadoEn is not null)
                return true;

            sp.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema(mensaje.Correlacion);
            var unidad = sp.GetRequiredService<IUnidadDeTrabajo>();

            await using var transaccion = await unidad.IniciarTransaccionAsync(ct);
            // RegistroDeBitacora no es un evento de dominio local: solo viaja por el outbox hacia Reportería.
            if (mensaje.Tipo != "RegistroDeBitacora")
            {
                var evento = sp.GetRequiredService<SerializadorDeEventos>().Deserializar(mensaje.Tipo, mensaje.Contenido);
                await (Task)Manejar.MakeGenericMethod(evento.GetType()).Invoke(null, new object[] { sp, evento, ct })!;
            }
            await sp.GetRequiredService<IPublicadorDeIntegracion>().Publicar(mensaje, ct);

            mensaje.ProcesadoEn = sp.GetRequiredService<IReloj>().Ahora;
            await unidad.ConfirmarAsync(ct);
            await transaccion.CompletarAsync(ct);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo despachar el mensaje {MensajeId} del outbox; se reintentará", mensajeId);
            await RegistrarFalla(mensajeId, ex, ct);
            return false;
        }
    }

    private static async Task ManejarConTipo<TEvento>(IServiceProvider sp, TEvento evento, CancellationToken ct)
        where TEvento : IEventoDeDominio
    {
        foreach (var manejador in sp.GetServices<IManejadorDeEvento<TEvento>>())
        {
            var resultado = await manejador.Manejar(evento, ct);
            if (resultado.EsFallo)
                throw new InvalidOperationException(
                    $"{manejador.GetType().Name} no pudo procesar {typeof(TEvento).Name}: {resultado.Error}");
        }
    }

    private async Task RegistrarFalla(Guid mensajeId, Exception ex, CancellationToken ct)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        var mensaje = await db.Outbox.SingleOrDefaultAsync(o => o.Id == mensajeId, ct);
        if (mensaje is null) return;

        mensaje.Intentos++;
        mensaje.UltimoError = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;
        await db.SaveChangesAsync(ct);
    }
}

/// <summary>Trabajo recurrente de Hangfire que vacía el outbox.</summary>
public sealed class TrabajoDespacharOutbox
{
    public const string Id = "administracion-despachar-outbox";

    private readonly DespachadorDeOutbox _despachador;

    public TrabajoDespacharOutbox(DespachadorDeOutbox despachador) => _despachador = despachador;

    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    [AutomaticRetry(Attempts = 0)]
    public Task Ejecutar() => _despachador.ProcesarPendientesAsync();
}
