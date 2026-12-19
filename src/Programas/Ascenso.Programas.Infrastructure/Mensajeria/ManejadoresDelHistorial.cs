using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

/// <summary>
/// HU-39 (design decisión 1): proyecta en el historial los eventos de las Áreas 1 (postulaciones), 5 (estado de la beca y
/// reportes académicos) y 4 (desembolsos). La idempotencia la da <c>eventos_procesados</c> del receptor.
/// </summary>
public sealed class ManejadorDelHistorial : IManejadorDeEventoDeIntegracion
{
    private readonly BecasDbContext _db;
    private readonly IReloj _reloj;
    private readonly Func<BecasDbContext, JsonElement, DateTimeOffset, CancellationToken, Task> _proyectar;

    private ManejadorDelHistorial(BecasDbContext db, IReloj reloj, string tipo, Func<BecasDbContext, JsonElement, DateTimeOffset, CancellationToken, Task> proyectar)
    {
        _db = db;
        _reloj = reloj;
        Tipo = tipo;
        _proyectar = proyectar;
    }

    public string Tipo { get; }

    public Task ManejarAsync(JsonElement contenido, CancellationToken ct)
    {
        var instante = _reloj.Ahora;
        if (Tipo is "BecaRevocada" or "BecaConcluida" && contenido.TryGetProperty("instante", out var cierre))
            instante = cierre.GetDateTimeOffset().ToUniversalTime();
        if (Tipo == "DesembolsoPagado" && contenido.TryGetProperty("ocurridoEn", out var pago))
            instante = pago.GetDateTimeOffset().ToUniversalTime();
        return _proyectar(_db, contenido, instante, ct);
    }

    /// <summary>Tipos de evento que proyecta el historial.</summary>
    public static IReadOnlyCollection<string> Tipos => Proyecciones.Keys;

    public static IManejadorDeEventoDeIntegracion Crear(string tipo, BecasDbContext db, IReloj reloj) => new ManejadorDelHistorial(db, reloj, tipo, Proyecciones[tipo]);

    private static readonly Dictionary<string, Func<BecasDbContext, JsonElement, DateTimeOffset, CancellationToken, Task>> Proyecciones = new()
    {
        // Área 1 · postulaciones (estados con el nombre del PRD)
        ["PostulacionRecibida"] = (db, c, ahora, ct) => Postulacion(db, c, ahora, "Recibida", conMotivo: false, ct),
        ["PostulacionEnVerificacion"] = (db, c, ahora, ct) => Postulacion(db, c, ahora, "En verificación", conMotivo: false, ct),
        ["PostulacionEnEvaluacion"] = (db, c, ahora, ct) => Postulacion(db, c, ahora, "En evaluación", conMotivo: false, ct),
        ["PostulacionNoElegible"] = (db, c, ahora, ct) => Postulacion(db, c, ahora, "No elegible", conMotivo: true, ct),
        ["PostulacionRetirada"] = (db, c, ahora, ct) => Postulacion(db, c, ahora, "Retirada", conMotivo: true, ct),

        // Área 5 · estado de la beca
        ["BecaOtorgada"] = (db, c, ahora, ct) => ProyectarOtorgamiento(db, c, ahora, "Otorgada", ct),
        ["BecaActivada"] = (db, c, ahora, ct) => ProyectarOtorgamiento(db, c, ahora, "Activa", ct),
        ["BecaRenovada"] = (db, c, ahora, ct) => Beca(db, c, ahora, "Renovada", ct),
        ["BecaSuspendida"] = (db, c, ahora, ct) => Beca(db, c, ahora, "Suspendida", ct),
        ["BecaReactivada"] = (db, c, ahora, ct) => Beca(db, c, ahora, "Activa", ct),
        ["BecaRevocada"] = (db, c, ahora, ct) => Beca(db, c, ahora, "Revocada", ct),
        ["BecaConcluida"] = (db, c, ahora, ct) => Beca(db, c, ahora, "Concluida", ct),

        // Área 5 · cumplimiento académico por periodo
        ["ReporteAcademicoRecibido"] = (db, c, ahora, ct) => Reporte(db, c, ahora, "Recibido", ct),
        ["ReporteAcademicoTardio"] = (db, c, ahora, ct) => Reporte(db, c, ahora, "Tardío", ct),
        ["ReporteAcademicoCertificadoPorUniversidad"] = (db, c, ahora, ct) => Reporte(db, c, ahora, "Certificado", ct),
        ["ReporteAcademicoNoEntregado"] = (db, c, ahora, ct) => Reporte(db, c, ahora, "No entregado", ct),

        // Área 4 · desembolsos
        ["DesembolsoPagado"] = DesembolsoPagado,
        ["DesembolsoDevuelto"] = DesembolsoDevuelto
    };

    private static async Task Postulacion(BecasDbContext db, JsonElement c, DateTimeOffset ahora, string estado, bool conMotivo, CancellationToken ct)
    {
        var id = c.GetProperty("postulacionId").GetGuid();
        // Serializa también la primera inserción, cuando todavía no existe una fila que bloquear.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT pg_advisory_xact_lock(hashtextextended({$"historial-postulacion:{id:D}"}, 0))
            """, ct);
        var fila = await db.HistorialPostulaciones.FirstOrDefaultAsync(p => p.PostulacionId == id, ct);
        if (fila?.Estado == "Retirada") return;
        if (fila is null)
        {
            var recibida = c.TryGetProperty("recibidaEn", out var dato) && dato.ValueKind == JsonValueKind.String
                && dato.TryGetDateTimeOffset(out var instante) ? instante : Fecha(c, ahora);
            fila = new HistorialPostulacionFila { PostulacionId = id, RecibidaEn = recibida };
            await db.HistorialPostulaciones.AddAsync(fila, ct);
        }

        fila.PostulanteId = Id(c, "postulanteId") ?? fila.PostulanteId;
        fila.Identificacion = Texto(c, "identificacion") ?? fila.Identificacion;
        fila.ProgramaId = Id(c, "programaId") ?? fila.ProgramaId;
        fila.CicloId = Id(c, "cicloId") ?? fila.CicloId;
        fila.PeriodoAcademicoId = Id(c, "periodoAcademicoId") ?? fila.PeriodoAcademicoId;
        fila.Estado = estado;
        fila.Motivo = conMotivo ? Texto(c, "motivo") : null;
        fila.ActualizadaEn = ahora;
    }

    private static async Task ProyectarOtorgamiento(BecasDbContext db, JsonElement c, DateTimeOffset ahora,
        string estado, CancellationToken ct)
    {
        var becaId = c.GetProperty("becaId").GetGuid();
        if (Id(c, "personaId") is not Guid persona || Id(c, "programaId") is not Guid programaId
            || Id(c, "periodoAcademicoId") is not Guid periodo
            || !c.TryGetProperty("montoAprobadoDelPeriodo", out var importe) || !importe.TryGetDecimal(out var monto))
        {
            if (estado == "Activa") await Beca(db, c, ahora, estado, ct);
            return;
        }

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT pg_advisory_xact_lock(hashtextextended({$"historial-beca:{becaId:D}"}, 0))
            """, ct);
        var fila = await db.HistorialBecas.FirstOrDefaultAsync(b => b.BecaId == becaId, ct);
        var instante = DateTimeOffset.TryParse(Texto(c, "instante"), out var fecha) ? fecha.ToUniversalTime() : ahora;
        if (fila is not null)
        {
            // El otorgamiento puede llegar después de la activación. Solo completa la fecha de origen.
            if (estado == "Otorgada" && instante < fila.OtorgadaEn)
                fila.OtorgadaEn = instante;
            if (estado == "Activa" && fila.Estado == "Otorgada")
            {
                fila.Estado = estado;
                fila.Motivo = null;
                fila.ActualizadaEn = instante;
            }
            return;
        }

        var identificacion = await db.PostulacionesSeleccionadas.AsNoTracking()
            .Where(s => s.PostulanteId == persona && s.ProgramaId == programaId && s.PeriodoAcademicoId == periodo)
            .OrderByDescending(s => s.RecibidaEn).Select(s => s.Identificacion).FirstOrDefaultAsync(ct);
        var programa = await db.Programas.AsNoTracking().FirstOrDefaultAsync(p => p.Id == programaId, ct);
        db.HistorialBecas.Add(new HistorialBecaFila
        {
            BecaId = becaId,
            PostulanteId = persona,
            Identificacion = identificacion ?? string.Empty,
            ProgramaId = programaId,
            PeriodoAcademicoId = periodo,
            Cobertura = programa?.Cobertura.Tipo.ToString() ?? "—",
            EsCompleta = programa?.Cobertura is Ascenso.Programas.Domain.Programas.CoberturaTotal,
            MontoPorPeriodo = monto,
            Estado = estado,
            OtorgadaEn = instante,
            ActualizadaEn = instante
        });
    }
    private static async Task Beca(BecasDbContext db, JsonElement c, DateTimeOffset ahora, string estado, CancellationToken ct)
    {
        var id = c.GetProperty("becaId").GetGuid();
        var fila = await db.HistorialBecas.FirstOrDefaultAsync(b => b.BecaId == id, ct);
        if (fila is null) return;                                                                    // la beca nace con OfertaAceptada

        if (fila.Estado is "Revocada" or "Concluida") return;
        if (estado == "Renovada" && Id(c, "periodoAcademicoId") is Guid periodo)
            fila.PeriodoAcademicoId = periodo;
        fila.Estado = estado;
        fila.Motivo = estado is "Activa" ? null : Texto(c, "motivo") ?? Texto(c, "causa") ?? fila.Motivo;
        fila.ActualizadaEn = ahora;
    }

    private static async Task Reporte(BecasDbContext db, JsonElement c, DateTimeOffset ahora, string resultado, CancellationToken ct)
        => await db.HistorialReportes.AddAsync(new HistorialReporteFila
        {
            Id = Guid.NewGuid(), BecaId = c.GetProperty("becaId").GetGuid(), PeriodoAcademicoId = Id(c, "periodoAcademicoId") ?? Guid.Empty,
            Resultado = resultado, RegistradoEn = ahora
        }, ct);

    // Ambos upserts se confirman junto al registro de evento procesado. Si la devolución llega primero,
    // la fila conserva su monto devuelto y el pago completa los datos que faltan.
    private static Task DesembolsoPagado(BecasDbContext db, JsonElement c, DateTimeOffset ahora, CancellationToken ct)
        => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO programas.historial_desembolsos AS historial
                (desembolso_id, beca_id, monto, monto_devuelto, registrado_en)
            VALUES ({c.GetProperty("desembolsoId").GetGuid()}, {c.GetProperty("becaId").GetGuid()}, {c.GetProperty("monto").GetDecimal()}, 0, {ahora.ToUniversalTime()})
            ON CONFLICT (desembolso_id) DO UPDATE
            SET beca_id = excluded.beca_id, monto = excluded.monto, registrado_en = excluded.registrado_en
            WHERE historial.beca_id IS NULL
            """, ct);

    private static Task DesembolsoDevuelto(BecasDbContext db, JsonElement c, DateTimeOffset ahora, CancellationToken ct)
    {
        var id = c.GetProperty("desembolsoId").GetGuid();
        var monto = (c.TryGetProperty("montoDevuelto", out var devuelto) ? devuelto : c.GetProperty("monto")).GetDecimal();
        if (monto <= 0)
            throw new JsonException("El monto devuelto debe ser positivo.");

        return db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO programas.historial_desembolsos AS historial
                (desembolso_id, beca_id, monto, monto_devuelto, registrado_en)
            VALUES ({id}, NULL, 0, {monto}, {ahora.ToUniversalTime()})
            ON CONFLICT (desembolso_id) DO UPDATE
            SET monto_devuelto = historial.monto_devuelto + excluded.monto_devuelto
            """, ct);
    }

    private static Guid? Id(JsonElement c, string propiedad)
        => c.TryGetProperty(propiedad, out var v) && v.ValueKind == JsonValueKind.String && Guid.TryParse(v.GetString(), out var g) ? g : null;

    private static string? Texto(JsonElement c, string propiedad)
        => c.TryGetProperty(propiedad, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()) ? v.GetString() : null;

    private static DateTimeOffset Fecha(JsonElement c, DateTimeOffset ahora)
        => c.TryGetProperty("fecha", out var v) && v.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(v.GetString(), out var f) ? f : ahora;
}
