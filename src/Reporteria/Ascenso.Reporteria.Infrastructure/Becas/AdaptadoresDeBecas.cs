using System.Globalization;
using System.Text.Json;
using Ascenso.Reporteria.Application.Consentimientos;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Consentimientos;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Reporteria.Infrastructure.Becas;

/// <summary>
/// Estado de la beca (eventos del Área 5: BecaActivada, BecaSuspendida, BecaReactivada, BecaRevocada, BecaConcluida),
/// becario ↔ usuario (BecarioHabilitado) y donantes (DonanteRegistrado). La beca nace con OfertaAceptada: un cambio de
/// estado que llega antes se reintenta.
/// </summary>
internal sealed class ProyeccionesDeBecas : IManejadorDeEventoRecibido
{
    private static readonly TimeSpan DesfaseDeLaFundacion = TimeSpan.FromHours(-4);

    private static readonly Dictionary<string, string> Estados = new(StringComparer.Ordinal)
    {
        ["BecaActivada"] = "Activa",
        ["BecaSuspendida"] = "Suspendida",
        ["BecaReactivada"] = "Activa",
        ["BecaRevocada"] = "Revocada",
        ["BecaConcluida"] = "Concluida"
    };

    private readonly ReporteriaDbContext _db;

    public ProyeccionesDeBecas(ReporteriaDbContext db) => _db = db;

    public bool Atiende(string tipo) => Estados.ContainsKey(tipo) || tipo is "BecarioHabilitado" or "DonanteRegistrado";

    public async Task<Result> ManejarAsync(EventoRecibidoParaProcesar evento, CancellationToken ct)
    {
        var c = evento.Contenido;
        var cuando = (evento.OcurridoEn ?? evento.RecibidoEn).ToUniversalTime();
        switch (evento.Tipo)
        {
            case "BecarioHabilitado":
                if (Id(c, "becarioId") is not { } becario || Id(c, "usuarioId") is not { } usuario) return Incompleto(evento.Tipo);
                var filaBecario = await _db.Becarios.FindAsync(new object[] { becario }, ct);
                if (filaBecario is null) _db.Becarios.Add(filaBecario = new BecarioProyectado { BecarioId = becario });
                filaBecario.UsuarioId = usuario;
                filaBecario.PostulanteId = Id(c, "postulanteId") ?? Guid.Empty;
                filaBecario.Nombre = Texto(c, "nombre") ?? Texto(c, "nombreCompleto") ?? filaBecario.Nombre;
                break;
            case "DonanteRegistrado":
                if (Id(c, "donanteId") is not { } donante) return Incompleto(evento.Tipo);
                var filaDonante = await _db.Donantes.FindAsync(new object[] { donante }, ct);
                if (filaDonante is null) _db.Donantes.Add(filaDonante = new DonanteProyectado { DonanteId = donante });
                filaDonante.Nombre = Texto(c, "nombre") ?? Texto(c, "razonSocial") ?? filaDonante.Nombre;
                filaDonante.Tipo = Texto(c, "tipo") ?? filaDonante.Tipo;
                break;
            default:
                if (Id(c, "becaId") is not { } becaId) return Incompleto(evento.Tipo);
                if (await _db.Becas.FindAsync(new object[] { becaId }, ct) is not { } beca)
                    return new Error("Beca.TodaviaNoProyectada", "La beca aún no llegó con OfertaAceptada; se reintenta.");
                beca.Estado = Estados[evento.Tipo];
                beca.FinalizadaEl = beca.Estado is "Revocada" or "Concluida"
                    ? DateOnly.FromDateTime(cuando.ToOffset(DesfaseDeLaFundacion).DateTime) : null;
                break;
        }
        await _db.SaveChangesAsync(ct);
        return Result.Exito();
    }

    private static Result Incompleto(string tipo) =>
        new Error("Validacion.EventoIncompleto", $"Al evento {tipo} le faltan datos para Reportería.");

    private static Guid? Id(JsonElement c, string nombre)
    {
        if (!c.TryGetProperty(nombre, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Object && (v.TryGetProperty("valor", out var x) || v.TryGetProperty("value", out x))) v = x;
        return v.ValueKind == JsonValueKind.String && Guid.TryParse(v.GetString(), out var id) && id != Guid.Empty ? id : null;
    }

    private static string? Texto(JsonElement c, string nombre) =>
        c.TryGetProperty(nombre, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())
            ? v.GetString()!.Trim() : null;
}

internal sealed class BecasDeReporteriaEnBase : IBecasDeReporteria
{
    private readonly ReporteriaDbContext _db;

    public BecasDeReporteriaEnBase(ReporteriaDbContext db) => _db = db;

    public async Task<BecaDelConsentimiento?> BecaAsync(Guid becaId, CancellationToken ct = default) =>
        await _db.Becas.AsNoTracking().Where(b => b.BecaId == becaId)
            .Select(b => new BecaDelConsentimiento(b.BecaId, b.BecarioId, b.ProgramaId, b.Estado, b.FinalizadaEl))
            .SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<BecaDelConsentimiento>> BecasDelBecarioAsync(IReadOnlyCollection<Guid> becarios, CancellationToken ct = default) =>
        await _db.Becas.AsNoTracking().Where(b => becarios.Contains(b.BecarioId)).OrderByDescending(b => b.OtorgadaEn)
            .Select(b => new BecaDelConsentimiento(b.BecaId, b.BecarioId, b.ProgramaId, b.Estado, b.FinalizadaEl))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> BecariosDelUsuarioAsync(UsuarioId usuario, CancellationToken ct = default) =>
        await _db.Becarios.AsNoTracking().Where(b => b.UsuarioId == usuario.Valor).Select(b => b.BecarioId).ToListAsync(ct);

    public async Task<IReadOnlyList<DonanteDto>> DonantesDelProgramaAsync(Guid programaId, CancellationToken ct = default) =>
        await (from a in _db.Aportes.AsNoTracking()
               where a.ProgramaId == programaId && a.DonanteId != null
               join d in _db.Donantes.AsNoTracking() on a.DonanteId equals d.DonanteId into donantes
               from d in donantes.DefaultIfEmpty()
               select new { Id = a.DonanteId!.Value, Nombre = d == null ? null : d.Nombre })
            .Distinct()
            .OrderBy(d => d.Nombre)
            .Select(d => new DonanteDto(d.Id, d.Nombre))
            .ToListAsync(ct);
}

internal sealed class ConsentimientosRepository : IConsentimientosRepository
{
    private readonly ReporteriaDbContext _db;

    public ConsentimientosRepository(ReporteriaDbContext db) => _db = db;

    public void Agregar(ConsentimientoDePresentacion consentimiento) => _db.Consentimientos.Add(consentimiento);

    public Task<ConsentimientoDePresentacion?> ObtenerAsync(Guid becaId, CancellationToken ct = default) =>
        _db.Consentimientos.SingleOrDefaultAsync(c => c.BecaId == becaId, ct);

    public async Task<IReadOnlyDictionary<Guid, ConsentimientoDePresentacion>> DeBecasAsync(IReadOnlyCollection<Guid> becas,
        CancellationToken ct = default) =>
        becas.Count == 0
            ? new Dictionary<Guid, ConsentimientoDePresentacion>()
            : await _db.Consentimientos.AsNoTracking().Where(c => becas.Contains(c.BecaId)).ToDictionaryAsync(c => c.BecaId, ct);
}
