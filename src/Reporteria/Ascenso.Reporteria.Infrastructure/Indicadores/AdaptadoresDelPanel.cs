using System.Text.Json;
using Ascenso.Reporteria.Application.Indicadores;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Indicadores;
using Ascenso.Reporteria.Infrastructure.Impacto;
using Ascenso.Reporteria.Infrastructure.Institucional;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Reporteria.Infrastructure.Indicadores;

/// <summary>Señales de riesgo de una beca (HU-80): cada una se enciende con su evento y se apaga cuando se resuelve.</summary>
public sealed class RiesgoDeBecaProyectado
{
    public Guid BecaId { get; set; }
    public bool PermanenciaIncumplida { get; set; }
    public bool CompromisoVencido { get; set; }
    public bool ReporteVencido { get; set; }
    public DateTimeOffset ActualizadoEn { get; set; }
}

/// <summary>
/// PermanenciaIncumplida/Cumplida (Área 5), CompromisoNoEntregadoATiempo/CompromisoCargado/CompromisoAprobado (Programas) y
/// ReporteAcademicoNoEntregado/Recibido (Área 5). Un evento más viejo que el último aplicado no cambia nada.
/// </summary>
internal sealed class ProyeccionesDeRiesgo : IManejadorDeEventoRecibido
{
    private static readonly Dictionary<string, Action<RiesgoDeBecaProyectado>> Cambios = new(StringComparer.Ordinal)
    {
        ["PermanenciaIncumplida"] = r => r.PermanenciaIncumplida = true,
        ["PermanenciaCumplida"] = r => r.PermanenciaIncumplida = false,
        ["CompromisoNoEntregadoATiempo"] = r => r.CompromisoVencido = true,
        ["CompromisoCargado"] = r => r.CompromisoVencido = false,
        ["CompromisoAprobado"] = r => r.CompromisoVencido = false,
        ["ReporteAcademicoNoEntregado"] = r => r.ReporteVencido = true,
        ["ReporteAcademicoRecibido"] = r => r.ReporteVencido = false,
        ["ReporteAcademicoTardio"] = r => r.ReporteVencido = false,
        ["ReporteAcademicoCertificadoPorUniversidad"] = r => r.ReporteVencido = false
    };

    private readonly ReporteriaDbContext _db;

    public ProyeccionesDeRiesgo(ReporteriaDbContext db) => _db = db;

    public bool Atiende(string tipo) => Cambios.ContainsKey(tipo);

    public async Task<Result> ManejarAsync(EventoRecibidoParaProcesar evento, CancellationToken ct)
    {
        if (Id(evento.Contenido, "becaId") is not { } beca)
            return new Error("Validacion.EventoIncompleto", $"Al evento {evento.Tipo} le falta becaId.");
        var cuando = (evento.OcurridoEn ?? evento.RecibidoEn).ToUniversalTime();
        var fila = await _db.Set<RiesgoDeBecaProyectado>().FindAsync(new object[] { beca }, ct);
        if (fila is null) _db.Add(fila = new RiesgoDeBecaProyectado { BecaId = beca, ActualizadoEn = DateTimeOffset.MinValue });
        if (cuando < fila.ActualizadoEn) return Result.Exito();
        Cambios[evento.Tipo](fila);
        fila.ActualizadoEn = cuando;
        await _db.SaveChangesAsync(ct);
        return Result.Exito();
    }

    private static Guid? Id(JsonElement c, string nombre)
    {
        if (c.ValueKind != JsonValueKind.Object || !c.TryGetProperty(nombre, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Object && (v.TryGetProperty("valor", out var x) || v.TryGetProperty("value", out x))) v = x;
        return v.ValueKind == JsonValueKind.String && Guid.TryParse(v.GetString(), out var id) && id != Guid.Empty ? id : null;
    }
}

/// <summary>Lee el panel del modelo de lectura; las fechas pasan a días de la Fundación (UTC-4).</summary>
internal sealed class ConsultaDelPanelEnBase : IConsultaDelPanel
{
    private static readonly TimeSpan DesfaseDeLaFundacion = TimeSpan.FromHours(-4);

    private readonly ReporteriaDbContext _db;

    public ConsultaDelPanelEnBase(ReporteriaDbContext db) => _db = db;

    public async Task<HechosDelPanel> HechosAsync(Guid? programaId, CancellationToken ct = default)
    {
        var postulaciones = await _db.Set<PostulacionProyectada>().AsNoTracking()
            .Where(p => programaId == null || p.ProgramaId == programaId)
            .Select(p => new { p.PostulacionId, p.ProgramaId, p.CicloId, p.UniversidadId, p.Estado, p.Fecha }).ToListAsync(ct);

        var presupuestos = await _db.Presupuestos.AsNoTracking()
            .Where(p => programaId == null || p.ProgramaId == programaId)
            .Select(p => new PresupuestoDelPanel(p.ProgramaId, p.Total, p.Comprometido, p.Desembolsado)).ToListAsync(ct);

        var becas = await (
                from b in _db.Becas.AsNoTracking()
                where programaId == null || b.ProgramaId == programaId
                join o in _db.Set<OfertaProyectada>().AsNoTracking() on b.OfertaId equals o.OfertaId into ofertas
                from o in ofertas.DefaultIfEmpty()
                join r in _db.Set<RiesgoDeBecaProyectado>().AsNoTracking() on b.BecaId equals r.BecaId into riesgos
                from r in riesgos.DefaultIfEmpty()
                select new
                {
                    b.BecaId, b.ProgramaId, UniversidadId = o == null ? (Guid?)null : o.UniversidadId,
                    CarreraId = o == null ? (Guid?)null : o.CarreraId, b.Estado, b.OtorgadaEn, b.FinalizadaEl,
                    Permanencia = r != null && r.PermanenciaIncumplida, Compromiso = r != null && r.CompromisoVencido,
                    Reporte = r != null && r.ReporteVencido
                })
            .ToListAsync(ct);

        return new HechosDelPanel(
            postulaciones.Select(p => new PostulacionDelPanel(p.PostulacionId, p.ProgramaId, p.CicloId, p.UniversidadId, p.Estado, Dia(p.Fecha))).ToList(),
            presupuestos,
            becas.Select(b => new BecaDelPanel(b.BecaId, b.ProgramaId, b.UniversidadId, b.CarreraId, b.Estado, Dia(b.OtorgadaEn), b.FinalizadaEl,
                b.Permanencia, b.Compromiso, b.Reporte)).ToList());
    }

    private static DateOnly Dia(DateTimeOffset fecha) => DateOnly.FromDateTime(fecha.ToOffset(DesfaseDeLaFundacion).DateTime);
}
