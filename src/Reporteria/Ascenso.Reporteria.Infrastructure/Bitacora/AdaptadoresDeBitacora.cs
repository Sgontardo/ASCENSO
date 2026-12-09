using System.Text.Json;
using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Application.Bitacora;
using Ascenso.Reporteria.Domain.Bitacora;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Hangfire;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Reporteria.Infrastructure.Bitacora;

/// <summary>
/// Cadena de la bitácora en PostgreSQL. Para sellar toma un candado de la transacción (<c>pg_advisory_xact_lock</c>):
/// así el último sello se lee de a uno y dos registros nunca comparten secuencia ni sello anterior. Dentro del mismo
/// alcance recuerda el último sello para encadenar varios registros de la misma transacción.
/// </summary>
internal sealed class CadenaDeBitacora : ICadenaDeBitacora, ILecturaDeLaCadena
{
    /// <summary>Llave del candado de la cadena (cualquier número fijo, único en la base del servicio).</summary>
    private const long LlaveDelCandado = 70_070_070;

    private readonly ReporteriaDbContext _db;
    private readonly IReloj _reloj;
    private (long Secuencia, string Hash)? _ultimo;

    public CadenaDeBitacora(ReporteriaDbContext db, IReloj reloj)
    {
        _db = db;
        _reloj = reloj;
    }

    public async Task<bool> ExisteAsync(Guid claveDeIdempotencia, CancellationToken ct = default) =>
        _db.RegistrosDeBitacora.Local.Any(r => r.ClaveDeIdempotencia == claveDeIdempotencia)
        || await _db.RegistrosDeBitacora.AnyAsync(r => r.ClaveDeIdempotencia == claveDeIdempotencia, ct);

    public async Task<RegistroDeBitacora> AgregarAsync(EntradaDeBitacora entrada, CancellationToken ct = default)
    {
        if (_db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("La bitácora se sella dentro de la transacción de la operación.");

        if (_ultimo is null)
        {
            await _db.Database.ExecuteSqlRawAsync($"SELECT pg_advisory_xact_lock({LlaveDelCandado})", ct);
            var ultimo = await _db.RegistrosDeBitacora.AsNoTracking()
                .OrderByDescending(r => r.Secuencia)
                .Select(r => new { r.Secuencia, r.Hash })
                .FirstOrDefaultAsync(ct);
            _ultimo = ultimo is null ? (0, RegistroDeBitacora.HashDeOrigen) : (ultimo.Secuencia, ultimo.Hash);
        }

        var registro = RegistroDeBitacora.Sellar(entrada, _ultimo.Value.Secuencia + 1, _ultimo.Value.Hash, _reloj.Ahora);
        _db.RegistrosDeBitacora.Add(registro);
        _ultimo = (registro.Secuencia, registro.Hash);
        return registro;
    }

    public async Task<IReadOnlyList<RegistroDeBitacora>> TramoAsync(long despuesDeSecuencia, int tamano, CancellationToken ct = default) =>
        await _db.RegistrosDeBitacora.AsNoTracking()
            .Where(r => r.Secuencia > despuesDeSecuencia)
            .OrderBy(r => r.Secuencia)
            .Take(tamano)
            .ToListAsync(ct);
}

/// <summary>Encola un evento de integración en el outbox; se guarda con la transacción en curso.</summary>
internal sealed class AvisosDeIntegracionPorOutbox : IAvisosDeIntegracion
{
    private readonly ReporteriaDbContext _db;
    private readonly IReloj _reloj;
    private readonly ICorrelacion _correlacion;

    public AvisosDeIntegracionPorOutbox(ReporteriaDbContext db, IReloj reloj, ICorrelacion correlacion)
    {
        _db = db;
        _reloj = reloj;
        _correlacion = correlacion;
    }

    public void Encolar(string tipo, object contenido) =>
        _db.Outbox.Add(new MensajeDeOutbox
        {
            Id = Guid.NewGuid(),
            Tipo = tipo,
            Contenido = JsonSerializer.Serialize(contenido, SerializadorDeEventos.Opciones),
            OcurridoEn = _reloj.Ahora,
            Correlacion = _correlacion.Id
        });
}

/// <summary>Consolida en la cadena cada <c>RegistroDeBitacora</c> que publican los otros servicios.</summary>
internal sealed class ConsolidarAlRecibirRegistroDeBitacora : IManejadorDeEventoRecibido
{
    private readonly ISender _mediador;

    public ConsolidarAlRecibirRegistroDeBitacora(ISender mediador) => _mediador = mediador;

    public bool Atiende(string tipo) => tipo == LectorDeRegistroRecibido.TipoDelContrato;

    public async Task<Result> ManejarAsync(EventoRecibidoParaProcesar evento, CancellationToken ct)
    {
        var leido = LectorDeRegistroRecibido.Leer(evento.Contenido,
            string.IsNullOrWhiteSpace(evento.Origen) ? "Desconocido" : evento.Origen, evento.OcurridoEn, evento.RecibidoEn);
        if (leido.EsFallo) return leido.Error;
        return await _mediador.Send(new ConsolidarRegistroDeBitacora(leido.Valor), ct);
    }
}

/// <summary>Trabajo diario de Hangfire que verifica la cadena (HU-70 FA-3).</summary>
public sealed class TrabajoVerificarIntegridadDeLaBitacora
{
    public const string Id = "reporteria-verificar-integridad-de-la-bitacora";
    public const string ClaveCron = "Bitacora:CronDeVerificacion";
    public const string CronPorDefecto = "0 3 * * *";

    private readonly IServiceScopeFactory _alcances;

    public TrabajoVerificarIntegridadDeLaBitacora(IServiceScopeFactory alcances) => _alcances = alcances;

    [DisableConcurrentExecution(timeoutInSeconds: 3600)]
    public async Task<ResultadoDeVerificacion> Ejecutar()
    {
        await using var alcance = _alcances.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<Contexto.ContextoDeEjecucion>()
            .EstablecerSistema(proceso: Auditoria.ProcesoDeVerificacion);
        var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>().Send(new VerificarIntegridadDeLaBitacora());
        return resultado.EsExito
            ? resultado.Valor
            : throw new InvalidOperationException($"La verificación de la bitácora no terminó: {resultado.Error}");
    }
}
