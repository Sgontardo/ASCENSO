using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Globalization;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

internal class PeriodoReporteFila
{
    public Guid Id { get; set; }
    public Guid PeriodoAcademicoId { get; set; }
    public Guid? ProgramaId { get; set; }
    public required string Periodo { get; set; }
    public DateOnly Limite { get; set; }
}
internal class SeguimientoFila
{
    public Guid Id { get; set; }
    public Guid BecaId { get; set; }
    public Guid PeriodoAcademicoId { get; set; }
    public required string Periodo { get; set; }
    public DateOnly Limite { get; set; }
    public int Version { get; set; }
    public long VersionCertificada { get; set; }
    public bool Discrepancia { get; set; }
    public bool RetiroInformado { get; set; }
    public bool SinCertificacion { get; set; }
    public uint Xmin { get; set; }
}
internal class ReporteFila
{
    public Guid Id { get; set; }
    public Guid SeguimientoId { get; set; }
    public int Version { get; set; }
    public bool EsVigente { get; set; }
    public required string Datos { get; set; }
}
internal sealed class Seguimientos(GestionDeBecasDbContext db, IRegistroDeEventosProcesados registro, IReloj reloj, EvaluacionesDePermanencia evaluaciones) : ISeguimientos
{
    const string Manejador = nameof(ProcesarPeriodoDeReporteAbierto);
    public Task<bool> Procesado(Guid evento, CancellationToken ct) => registro.YaFueProcesadoAsync(evento, Manejador, ct);
    public async Task<Result> Abrir(ProcesarPeriodoDeReporteAbierto e, CancellationToken ct)
    {
        // Serializa aperturas globales y por programa dentro de la transacción del comando.
        await db.Database.ExecuteSqlRawAsync("LOCK TABLE periodos_de_reporte IN SHARE ROW EXCLUSIVE MODE", ct);
        if (await Procesado(e.EventoId, ct)) return Result.Exito();
        var previo = await db.Set<PeriodoReporteFila>().SingleOrDefaultAsync(x => x.PeriodoAcademicoId == e.PeriodoAcademicoId && x.ProgramaId == e.ProgramaId, ct);
        if (previo != null && (previo.Limite != e.FechaLimiteDeEntrega || previo.Periodo != e.Periodo))
            return Error.Conflicto("El periodo ya se abrió con otros datos.");
        if (previo == null) db.Add(new PeriodoReporteFila { PeriodoAcademicoId = e.PeriodoAcademicoId, Periodo = e.Periodo, ProgramaId = e.ProgramaId, Limite = e.FechaLimiteDeEntrega });
        var becas = await db.Becas.Where(b => b.PeriodoAcademicoId == e.PeriodoAcademicoId &&
            (e.ProgramaId == null || b.ProgramaId == e.ProgramaId) &&
            (b.Estado == "Activa" || b.Estado == "Renovada" || b.Estado == "Suspendida") &&
            !db.Set<SeguimientoFila>().Any(s => s.BecaId == b.Id && s.PeriodoAcademicoId == e.PeriodoAcademicoId))
            .Select(b => b.Id).ToListAsync(ct);
        foreach (var id in becas)
        {
            var apertura = SeguimientoAcademico.Abrir(id, e.PeriodoAcademicoId, e.Periodo, e.FechaLimiteDeEntrega);
            if (apertura.EsFallo) return apertura.Error;
            db.Add(new SeguimientoFila { Id = apertura.Valor.Id, BecaId = id, PeriodoAcademicoId = e.PeriodoAcademicoId, Periodo = e.Periodo, Limite = e.FechaLimiteDeEntrega });
        }
        await registro.MarcarProcesadoAsync(e.EventoId, Manejador, reloj.Ahora, ct);
        return Result.Exito();
    }

    public async Task<Result<ContextoReporte>> Buscar(Guid persona, string periodo, Guid? beca, Guid? reporte, bool bloquear, CancellationToken ct)
    {
        if (beca != null && !await db.Becas.AnyAsync(x => x.Id == beca && x.PersonaId == persona, ct)) return Error.AccesoDenegado;
        var filas = await (from s in db.Set<SeguimientoFila>()
                           join b in db.Becas on s.BecaId equals b.Id
                           where b.PersonaId == persona && s.Periodo == periodo && (beca == null || b.Id == beca) &&
                           (reporte == null || db.Set<ReporteFila>().Any(r => r.Id == reporte && r.SeguimientoId == s.Id))
                           select new { s, b }).Take(2).ToArrayAsync(ct);
        if (filas.Length == 0) return reporte != null ? Error.AccesoDenegado : Error.NoEncontrado("Sin seguimiento para ese periodo.");
        if (filas.Length > 1) return Error.Validacion("Seleccione becaId.");
        var f = filas[0];
        var id = f.b.Id;
        var pid = f.s.PeriodoAcademicoId;
        if (bloquear) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM becas WHERE id={id} FOR UPDATE", ct);
        var json = await db.Database.SqlQuery<string>($"""
            SELECT datos::text AS "Value" FROM reportes_academicos_certificados WHERE beca_id={id} AND periodo_academico_id={pid}
            """).SingleOrDefaultAsync(ct);
        Certificado? certificado = null;
        if (json != null)
        {
            var c = JsonSerializer.Deserialize<ReporteAcademicoCertificado>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            var valores = c.Valores.ToDictionary(x => x.Key, x => x.Value.Numero?.ToString(CultureInfo.InvariantCulture) ??
                x.Value.SiNo?.ToString() ?? x.Value.Texto ?? x.Value.Archivo ?? "");
            certificado = new(c.Version, new(c.Promedio, c.MateriasAprobadas, c.MateriasReprobadas, c.EstadoMatricula ?? (c.MatriculaVigente ? "Inscrito" : null), valores),
                c.EscalaMaxima, c.ReferenciaDeCertificacion);
        }
        var versiones = await db.Set<ReporteFila>().Where(r => r.SeguimientoId == f.s.Id).OrderBy(x => x.Version).ToListAsync(ct);
        var seguimiento = new SeguimientoAcademico(f.s.Id, id, pid, periodo, f.s.Limite, versiones.Select(x => JsonSerializer.Deserialize<ReporteAcademico>(x.Datos)!));
        await evaluaciones.Restaurar(seguimiento, f.s.Discrepancia, ct);
        return new ContextoReporte(id, f.b.BecarioId, persona, f.b.ProgramaId, f.b.UniversidadId, pid, seguimiento, certificado);
    }
    public async Task Guardar(SeguimientoAcademico s, CancellationToken ct)
    {
        var raiz = db.Set<SeguimientoFila>().Local.Single(x => x.Id == s.Id);
        raiz.Version++;
        foreach (var anterior in db.Set<ReporteFila>().Local.Where(x => x.SeguimientoId == s.Id && x.EsVigente))
        {
            anterior.EsVigente = false;
            anterior.Datos = JsonSerializer.Serialize(s.Reportes.Single(x => x.Id == anterior.Id));
        }
        // Libera el índice parcial antes de insertar la versión vigente, dentro de la misma transacción.
        await db.SaveChangesAsync(ct);
        var v = s.Vigente!;
        db.Add(new ReporteFila { Id = v.Id, SeguimientoId = s.Id, Version = v.Version, EsVigente = true, Datos = JsonSerializer.Serialize(v) });
        evaluaciones.Guardar(s);
        db.RegistrarAgregado(s);
    }
}
