using System.Globalization;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Comunicaciones.Infrastructure.Recordatorios;

/// <summary>Proyección local de una beca vigente para abrir plazos del Área 5 sin consultar bases de otras áreas.</summary>
public sealed class BecaVigenteParaPlazos
{
    public Guid BecaId { get; set; }
    public Guid BecarioId { get; set; }
    public Guid ProgramaId { get; set; }
    public bool Vigente { get; set; }
}

internal sealed class PlazosRepository : IPlazosRepository
{
    private readonly ComunicacionesDbContext _db;

    public PlazosRepository(ComunicacionesDbContext db) => _db = db;

    public Task<Plazo?> ObtenerAsync(PlazoId id, CancellationToken ct = default) =>
        _db.Plazos.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<IReadOnlyList<Plazo>> PendientesDeAsync(TipoDePlazo tipo, Guid referenciaId, CancellationToken ct = default)
    {
        // Primero lo que ya está en memoria: el mismo evento puede abrir y luego tocar el plazo en la misma transacción.
        var locales = _db.Plazos.Local
            .Where(p => p.Tipo == tipo && p.ReferenciaId == referenciaId && p.Estado == EstadoDePlazo.Pendiente).ToList();
        var guardados = await _db.Plazos
            .Where(p => p.Tipo == tipo && p.ReferenciaId == referenciaId && p.Estado == EstadoDePlazo.Pendiente)
            .ToListAsync(ct);
        return locales.Union(guardados).ToList();
    }

    public async Task<IReadOnlyList<Plazo>> PendientesConEvaluacionAsync(Guid evaluacionId, CancellationToken ct = default) =>
        await _db.Plazos
            .Where(p => p.Tipo == TipoDePlazo.RevisionDelComite && p.Estado == EstadoDePlazo.Pendiente
                        && EF.Property<List<Guid>>(p, "_evaluaciones").Contains(evaluacionId))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Plazo>> PendientesDelComiteDelResponsableAsync(Guid responsableId, CancellationToken ct = default)
    {
        var locales = _db.Plazos.Local
            .Where(p => p.Tipo == TipoDePlazo.RevisionDelComite && p.ResponsableId == responsableId
                        && p.Estado == EstadoDePlazo.Pendiente).ToList();
        var guardados = await _db.Plazos
            .Where(p => p.Tipo == TipoDePlazo.RevisionDelComite && p.ResponsableId == responsableId
                        && p.Estado == EstadoDePlazo.Pendiente)
            .ToListAsync(ct);
        return locales.Union(guardados).ToList();
    }

    public async Task<IReadOnlyList<Plazo>> PendientesDelBecarioAsync(Guid becarioId, Guid? programaId = null,
        CancellationToken ct = default)
    {
        var locales = _db.Plazos.Local
            .Where(p => p.Estado == EstadoDePlazo.Pendiente && p.TipoDeResponsable == TipoDeDestinatario.Becario
                        && p.ResponsableId == becarioId && (programaId == null || p.ProgramaId == programaId)).ToList();
        var guardados = await _db.Plazos
            .Where(p => p.Estado == EstadoDePlazo.Pendiente && p.TipoDeResponsable == TipoDeDestinatario.Becario
                        && p.ResponsableId == becarioId && (programaId == null || p.ProgramaId == programaId))
            .ToListAsync(ct);
        return locales.Union(guardados).ToList();
    }

    public async Task<bool> ExisteCumplidoAsync(TipoDePlazo tipo, Guid referenciaId, CancellationToken ct = default)
    {
        if (_db.Plazos.Local.Any(p => p.Tipo == tipo && p.ReferenciaId == referenciaId && p.Estado == EstadoDePlazo.Cumplido))
            return true;
        return await _db.Plazos.AnyAsync(p => p.Tipo == tipo && p.ReferenciaId == referenciaId
                                               && p.Estado == EstadoDePlazo.Cumplido, ct);
    }

    public void Agregar(Plazo plazo) => _db.Plazos.Add(plazo);
}

/// <summary>Lee la proyección local de becas vigentes para los plazos del Área 5.</summary>
public sealed class BecasVigentesParaPlazosEnBase : IBecasVigentesParaPlazos
{
    private readonly ComunicacionesDbContext _db;

    public BecasVigentesParaPlazosEnBase(ComunicacionesDbContext db) => _db = db;

    public async Task<IReadOnlyList<BecaVigente>> VigentesAsync(Guid? programaId, CancellationToken ct = default) =>
        await _db.Set<BecaVigenteParaPlazos>().AsNoTracking()
            .Where(b => b.Vigente && (programaId == null || b.ProgramaId == programaId))
            .Select(b => new BecaVigente(b.BecaId, b.BecarioId, b.ProgramaId))
            .ToListAsync(ct);
}

internal sealed class PoliticasDeComunicacionRepository : IPoliticasDeComunicacionRepository
{
    private readonly ComunicacionesDbContext _db;

    public PoliticasDeComunicacionRepository(ComunicacionesDbContext db) => _db = db;

    public Task<PoliticaDeComunicacion?> ObtenerAsync(Guid programaId, CancellationToken ct = default) =>
        _db.PoliticasDeComunicacion.FirstOrDefaultAsync(p => p.ProgramaId == programaId, ct);

    public void Agregar(PoliticaDeComunicacion politica) => _db.PoliticasDeComunicacion.Add(politica);
}

internal sealed class LecturaDePlazos : ILecturaDePlazos
{
    private readonly ComunicacionesDbContext _db;

    public LecturaDePlazos(ComunicacionesDbContext db) => _db = db;

    public async Task<IReadOnlyList<PlazoId>> PendientesAsync(DateTimeOffset ahora, bool delComite, CancellationToken ct = default) =>
        await _db.Plazos.AsNoTracking()
            .Where(p => p.Estado == EstadoDePlazo.Pendiente && p.FechaLimite > ahora
                        && (p.Tipo == TipoDePlazo.RevisionDelComite) == delComite)
            .Select(p => p.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PlazoId>> ConAvisoPendienteAsync(CancellationToken ct = default) =>
        await _db.Plazos.AsNoTracking()
            .Where(p => p.Estado == EstadoDePlazo.Pendiente && p.AsignacionesSinAvisar > 0)
            .Select(p => p.Id)
            .ToListAsync(ct);
}

/// <summary>
/// Fechas en la zona horaria de la Fundación (<c>Fundacion:ZonaHoraria</c>, por defecto America/Caracas) y feriados
/// configurados en <c>Fundacion:Feriados</c> o <c>FUNDACION_FERIADOS</c> (YYYY-MM-DD separados por coma o punto y coma).
/// </summary>
public sealed class HorarioDeLaFundacion : IHorarioDeLaFundacion
{
    public const string ClaveZonaHoraria = "Fundacion:ZonaHoraria";
    public const string ClaveFeriados = "FUNDACION_FERIADOS";
    public const string ClaveSeccionFeriados = "Fundacion:Feriados";
    public const string ZonaPorDefecto = "America/Caracas";

    private readonly IReloj _reloj;
    private readonly TimeZoneInfo _zona;

    public HorarioDeLaFundacion(IReloj reloj, IConfiguration configuracion)
    {
        _reloj = reloj;
        _zona = ZonaDesde(configuracion);
        Feriados = FeriadosDesde(configuracion);
    }

    public DateOnly Hoy => DateOnly.FromDateTime(ALaHoraLocal(_reloj.Ahora).DateTime);

    public IReadOnlySet<DateOnly> Feriados { get; }

    public DateTimeOffset ALaHoraLocal(DateTimeOffset momento) => TimeZoneInfo.ConvertTime(momento, _zona);

    public DateTimeOffset FinDelDiaLocal(DateOnly fecha)
    {
        var local = DateTime.SpecifyKind(fecha.ToDateTime(new TimeOnly(23, 59)), DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, _zona), TimeSpan.Zero);
    }

    public static TimeZoneInfo ZonaDesde(IConfiguration configuracion) =>
        TimeZoneInfo.FindSystemTimeZoneById(configuracion[ClaveZonaHoraria] is { Length: > 0 } zona ? zona : ZonaPorDefecto);

    private static IReadOnlySet<DateOnly> FeriadosDesde(IConfiguration configuracion)
    {
        var feriados = new HashSet<DateOnly>();
        AgregarFeriados(feriados, configuracion[ClaveSeccionFeriados], ClaveSeccionFeriados);
        AgregarFeriados(feriados, configuracion[ClaveFeriados], ClaveFeriados);
        foreach (var hijo in configuracion.GetSection(ClaveSeccionFeriados).GetChildren())
            AgregarFeriados(feriados, hijo.Value, $"{ClaveSeccionFeriados}:{hijo.Key}");
        return feriados;
    }

    private static void AgregarFeriados(HashSet<DateOnly> feriados, string? valor, string clave)
    {
        if (string.IsNullOrWhiteSpace(valor)) return;
        foreach (var token in valor.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!DateOnly.TryParseExact(token, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
                throw new InvalidOperationException(
                    $"El feriado '{token}' de {clave} no es una fecha válida en formato YYYY-MM-DD.");
            feriados.Add(fecha);
        }
    }
}
