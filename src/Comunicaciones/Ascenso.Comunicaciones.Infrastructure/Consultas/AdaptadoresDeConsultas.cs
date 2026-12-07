using System.Text.Json;
using Ascenso.Comunicaciones.Application.Consultas;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Consultas;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MediatR;

namespace Ascenso.Comunicaciones.Infrastructure.Consultas;

// ── Modelos de lectura alimentados por eventos de las otras áreas ────────────────────────────────────────────────

/// <summary>Una postulación (PostulacionRecibida, Área 1) o una beca (OfertaAceptada, Programas) y a quién pertenece.</summary>
public sealed class ExpedienteConocido
{
    public TipoDeExpediente Tipo { get; set; }
    public Guid Id { get; set; }
    public Guid ProgramaId { get; set; }

    /// <summary>postulanteId / personaId: identifica al solicitante ante el Área 7 (conflictos).</summary>
    public Guid PostulanteId { get; set; }

    /// <summary>Cuenta de Keycloak del postulante (el actor de PostulacionRecibida).</summary>
    public Guid? CuentaId { get; set; }
    public Guid? BecarioId { get; set; }
}

/// <summary>Becario ↔ cuenta (BecarioHabilitado de Programas).</summary>
public sealed class CuentaDeBecario
{
    public Guid BecarioId { get; set; }
    public Guid UsuarioId { get; set; }
}

/// <summary>Conflicto declarado por el personal con un postulante (ConflictoDeInteresDeclarado del Área 7).</summary>
public sealed class ConflictoConocido
{
    public Guid DeclaranteId { get; set; }
    public Guid PostulanteId { get; set; }
}

/// <summary>Responsable alterno asignado por la Dirección para un postulante (ResponsableReasignado).</summary>
public sealed class AlternoConocido
{
    public Guid PostulanteId { get; set; }
    public Guid AlternoId { get; set; }
    public Guid ResponsableOriginalId { get; set; }
}

public sealed class AdjuntoDeConsultaGuardado
{
    public Guid AdjuntoId { get; set; }
    public Guid ConsultaId { get; set; }
    public byte[] Contenido { get; set; } = Array.Empty<byte>();
}

/// <summary>
/// Proyecciones para las consultas: expedientes, cuentas de becarios, conflictos y alternos. Idempotentes (vuelven a
/// escribir lo mismo); un evento sin los datos mínimos se descarta.
/// </summary>
internal sealed class ProyeccionesDeConsultas : IManejadorDeEventoRecibido
{
    private static readonly HashSet<string> Tipos = new(StringComparer.Ordinal)
    {
        "PostulacionRecibida", "OfertaAceptada", "BecarioHabilitado", "ConflictoDeInteresDeclarado", "ResponsableReasignado"
    };

    private readonly ComunicacionesDbContext _db;

    public ProyeccionesDeConsultas(ComunicacionesDbContext db) => _db = db;

    public bool Atiende(string tipo) => Tipos.Contains(tipo);

    public async Task<Result> ManejarAsync(EventoRecibidoParaProcesar evento, CancellationToken ct)
    {
        var c = evento.Contenido;
        switch (evento.Tipo)
        {
            case "PostulacionRecibida":
                if (Id(c, "postulacionId") is not { } postulacion || Id(c, "programaId") is not { } programa
                    || (Id(c, "personaId") ?? Id(c, "postulanteId")) is not { } persona)
                    return Incompleto(evento.Tipo);
                var filaPostulacion = await Expediente(TipoDeExpediente.Postulacion, postulacion, ct);
                (filaPostulacion.ProgramaId, filaPostulacion.PostulanteId) = (programa, persona);
                filaPostulacion.CuentaId = Id(c, "actor") ?? Id(c, "cuentaId") ?? filaPostulacion.CuentaId;
                break;
            case "OfertaAceptada":
                if (Id(c, "becaId") is not { } beca || Id(c, "programaId") is not { } programaDeBeca || Id(c, "becarioId") is not { } becario)
                    return Incompleto(evento.Tipo);
                var filaBeca = await Expediente(TipoDeExpediente.Beca, beca, ct);
                (filaBeca.ProgramaId, filaBeca.BecarioId) = (programaDeBeca, becario);
                filaBeca.PostulanteId = Id(c, "postulanteId") ?? filaBeca.PostulanteId;
                break;
            case "BecarioHabilitado":
                if (Id(c, "becarioId") is not { } habilitado || Id(c, "usuarioId") is not { } usuario) return Incompleto(evento.Tipo);
                var cuenta = await _db.Set<CuentaDeBecario>().FindAsync(new object[] { habilitado }, ct);
                if (cuenta is null) _db.Add(cuenta = new CuentaDeBecario { BecarioId = habilitado });
                cuenta.UsuarioId = usuario;
                break;
            case "ConflictoDeInteresDeclarado":
                // El del comité (evaluadorId) lo maneja Evaluación; aquí solo el del personal del Área 7 (declaranteId).
                if (Id(c, "declaranteId") is not { } declarante || Id(c, "postulanteId") is not { } conPostulante) return Result.Exito();
                if (await _db.Set<ConflictoConocido>().FindAsync(new object[] { declarante, conPostulante }, ct) is null)
                    _db.Add(new ConflictoConocido { DeclaranteId = declarante, PostulanteId = conPostulante });
                break;
            case "ResponsableReasignado":
                if (Id(c, "postulanteId") is not { } deQuien || Id(c, "alternoId") is not { } alterno) return Incompleto(evento.Tipo);
                var fila = await _db.Set<AlternoConocido>().FindAsync(new object[] { deQuien, alterno }, ct);
                if (fila is null) _db.Add(fila = new AlternoConocido { PostulanteId = deQuien, AlternoId = alterno });
                fila.ResponsableOriginalId = Id(c, "responsableOriginalId") ?? fila.ResponsableOriginalId;
                break;
        }
        await _db.SaveChangesAsync(ct);
        return Result.Exito();
    }

    private async Task<ExpedienteConocido> Expediente(TipoDeExpediente tipo, Guid id, CancellationToken ct)
    {
        var fila = await _db.Set<ExpedienteConocido>().FindAsync(new object[] { tipo, id }, ct);
        if (fila is null) _db.Add(fila = new ExpedienteConocido { Tipo = tipo, Id = id });
        return fila;
    }

    private static Result Incompleto(string tipo) => new Error("Validacion.EventoIncompleto", $"Al evento {tipo} le faltan datos para las consultas.");

    private static Guid? Id(JsonElement c, string nombre)
    {
        if (c.ValueKind != JsonValueKind.Object || !c.TryGetProperty(nombre, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Object && (v.TryGetProperty("valor", out var x) || v.TryGetProperty("value", out x))) v = x;
        return v.ValueKind == JsonValueKind.String && Guid.TryParse(v.GetString(), out var id) && id != Guid.Empty ? id : null;
    }
}

internal sealed class ExpedientesConocidosEnBase : IExpedientesConocidos
{
    private readonly ComunicacionesDbContext _db;

    public ExpedientesConocidosEnBase(ComunicacionesDbContext db) => _db = db;

    public async Task<(Solicitante Solicitante, ReferenciaDeExpediente Expediente)?> DelSolicitanteAsync(UsuarioId cuenta, TipoDeExpediente tipo,
        Guid id, CancellationToken ct = default)
    {
        var expediente = await _db.Set<ExpedienteConocido>().AsNoTracking().SingleOrDefaultAsync(e => e.Tipo == tipo && e.Id == id, ct);
        if (expediente is null) return null;
        var referencia = new ReferenciaDeExpediente(tipo, id, expediente.ProgramaId);
        if (tipo == TipoDeExpediente.Postulacion)
            return expediente.CuentaId == cuenta.Valor
                ? (new Solicitante(cuenta, TipoDeSolicitante.Postulante, expediente.PostulanteId, null), referencia)
                : null;

        var becario = await _db.Set<CuentaDeBecario>().AsNoTracking().SingleOrDefaultAsync(b => b.BecarioId == expediente.BecarioId, ct);
        return becario?.UsuarioId == cuenta.Valor
            ? (new Solicitante(cuenta, TipoDeSolicitante.Becario, expediente.PostulanteId, expediente.BecarioId), referencia)
            : null;
    }
}

internal sealed class ConflictosConocidosEnBase : IConflictosConocidos
{
    private readonly ComunicacionesDbContext _db;

    public ConflictosConocidosEnBase(ComunicacionesDbContext db) => _db = db;

    public Task<bool> TieneConflictoAsync(UsuarioId personal, Guid personaId, CancellationToken ct = default) =>
        _db.Set<ConflictoConocido>().AnyAsync(c => c.DeclaranteId == personal.Valor && c.PostulanteId == personaId, ct);

    public async Task<IReadOnlyList<UsuarioId>> AlternosAsync(Guid personaId, CancellationToken ct = default) =>
        (await _db.Set<AlternoConocido>().AsNoTracking().Where(a => a.PostulanteId == personaId).Select(a => a.AlternoId).ToListAsync(ct))
        .Select(a => new UsuarioId(a)).ToList();

    public async Task<IReadOnlyList<Guid>> PersonasConConflictoAsync(UsuarioId personal, CancellationToken ct = default) =>
        await _db.Set<ConflictoConocido>().AsNoTracking().Where(c => c.DeclaranteId == personal.Valor).Select(c => c.PostulanteId).ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> PersonasComoAlternoAsync(UsuarioId personal, CancellationToken ct = default) =>
        await _db.Set<AlternoConocido>().AsNoTracking().Where(a => a.AlternoId == personal.Valor).Select(a => a.PostulanteId).ToListAsync(ct);
}

internal sealed class ConsultasRepository : IConsultasRepository
{
    private readonly ComunicacionesDbContext _db;

    public ConsultasRepository(ComunicacionesDbContext db) => _db = db;

    public void Agregar(Consulta consulta) => _db.Consultas.Add(consulta);

    public Task<Consulta?> ObtenerAsync(Guid id, CancellationToken ct = default) => _db.Consultas.SingleOrDefaultAsync(c => c.Id == id, ct);

    public Task<Consulta?> AbiertaConIdClienteAsync(UsuarioId solicitante, Guid idCliente, CancellationToken ct = default) =>
        _db.Consultas.Where(c => c.SolicitanteId == solicitante && c.Mensajes.Any(m => m.IdCliente == idCliente))
            .OrderBy(c => c.CreadaEn).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Guid>> AbiertasSinAvisoAsync(CancellationToken ct = default) =>
        await _db.Consultas.AsNoTracking().Where(c => c.Estado == EstadoDeConsulta.Abierta && !c.AvisoSinRespuestaEnviado)
            .Select(c => c.Id).ToListAsync(ct);
}

internal sealed class LecturaDeConsultas : ILecturaDeConsultas
{
    private const int LongitudDelExtracto = 140;

    private readonly ComunicacionesDbContext _db;

    public LecturaDeConsultas(ComunicacionesDbContext db) => _db = db;

    public async Task<IReadOnlyList<ResumenDeConsultaDto>> DelSolicitanteAsync(UsuarioId solicitante, CancellationToken ct = default) =>
        (await Filas(_db.Consultas.Where(c => c.SolicitanteId == solicitante), ct))
        .OrderBy(f => f.Estado == EstadoDeConsulta.Cerrada ? 1 : 0).ThenByDescending(f => f.UltimoMensajeEn)
        .Select(f => new ResumenDeConsultaDto(f.Id, f.Asunto, f.Estado.ToString(), f.TipoDeExpediente.ToString(), f.ExpedienteId, f.ProgramaId,
            f.DerivadaA, f.UltimoMensaje, f.UltimoMensajeEn, null, null, false))
        .ToList();

    public async Task<IReadOnlyList<ResumenDeConsulta>> CandidatasDeBandejaAsync(EstadoDeConsulta? estado, Guid? programaId, CancellationToken ct = default) =>
        await Filas(_db.Consultas.Where(c => (estado == null || c.Estado == estado) && (programaId == null || c.ProgramaId == programaId)), ct);

    private static async Task<List<ResumenDeConsulta>> Filas(IQueryable<Consulta> consultas, CancellationToken ct)
    {
        var filas = await consultas.AsNoTracking()
            .Select(c => new
            {
                c.Id, c.Asunto, c.Estado, c.TipoDeExpediente, c.ExpedienteId, c.ProgramaId, c.PersonaId, c.DerivadaA, c.UltimoMensajeEn,
                c.EsperandoDesde, Ultimo = c.Mensajes.OrderByDescending(m => m.EnviadoEn).Select(m => m.Texto).FirstOrDefault()
            })
            .ToListAsync(ct);
        return filas.Select(f => new ResumenDeConsulta(f.Id, f.Asunto, f.Estado, f.TipoDeExpediente, f.ExpedienteId, f.ProgramaId, f.PersonaId,
            f.DerivadaA, Extracto(f.Ultimo), f.UltimoMensajeEn, f.EsperandoDesde)).ToList();
    }

    private static string Extracto(string? texto) =>
        texto is null ? string.Empty : texto.Length <= LongitudDelExtracto ? texto : texto[..LongitudDelExtracto] + "…";
}

internal sealed class AdjuntosDeConsultasEnBase : IAdjuntosDeConsultas
{
    private readonly ComunicacionesDbContext _db;

    public AdjuntosDeConsultasEnBase(ComunicacionesDbContext db) => _db = db;

    public void Guardar(Guid consultaId, Guid adjuntoId, byte[] contenido) =>
        _db.Add(new AdjuntoDeConsultaGuardado { AdjuntoId = adjuntoId, ConsultaId = consultaId, Contenido = contenido });

    public async Task<byte[]?> LeerAsync(Guid consultaId, Guid adjuntoId, CancellationToken ct = default) =>
        (await _db.Set<AdjuntoDeConsultaGuardado>().AsNoTracking()
            .SingleOrDefaultAsync(a => a.AdjuntoId == adjuntoId && a.ConsultaId == consultaId, ct))?.Contenido;
}

internal sealed class PoliticaDeAdjuntosDesdeConfiguracion : IPoliticaDeAdjuntos
{
    public const string Clave = "Consultas:TamanoMaximoDelAdjuntoEnMb";

    public PoliticaDeAdjuntosDesdeConfiguracion(IConfiguration configuracion) =>
        TamanoMaximoEnBytes = Math.Clamp(configuracion.GetValue<int?>(Clave) ?? 10, 1, 50) * 1024L * 1024L;

    public long TamanoMaximoEnBytes { get; }
}

/// <summary>Cada hora: consultas Abiertas por más días hábiles que el límite del programa (HU-66 FA-1).</summary>
public sealed class TrabajoConsultasSinRespuesta
{
    public const string Id = "comunicaciones-consultas-sin-respuesta";

    private readonly IServiceScopeFactory _alcances;
    private readonly ILogger<TrabajoConsultasSinRespuesta> _logger;

    public TrabajoConsultasSinRespuesta(IServiceScopeFactory alcances, ILogger<TrabajoConsultasSinRespuesta> logger)
    {
        _alcances = alcances;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 0)]
    public async Task<int> Ejecutar(CancellationToken ct = default)
    {
        await using var alcance = _alcances.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<Contexto.ContextoDeEjecucion>().EstablecerSistema(Guid.NewGuid().ToString());
        var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>().Send(new DetectarConsultasSinRespuesta(), ct);
        if (resultado.EsFallo)
        {
            _logger.LogWarning("No se pudieron revisar las consultas sin respuesta: {Error}", resultado.Error);
            return 0;
        }
        return resultado.Valor;
    }
}
