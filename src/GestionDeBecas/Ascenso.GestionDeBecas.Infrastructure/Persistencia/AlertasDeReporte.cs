using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

internal sealed class AvisoFila
{
    public Guid Id { get; set; }
    public Guid SeguimientoId { get; set; }
    public Guid BecaId { get; set; }
    public Guid PeriodoAcademicoId { get; set; }
    public DateOnly Dia { get; set; }
    public int NumeroDeAviso { get; set; }
    public int DiasDeAtraso { get; set; }
    public DateTimeOffset Instante { get; set; }
    public Guid EventoId { get; set; }
    public Guid? CoordinadorId { get; set; }
    public Guid? EventoResumenId { get; set; }
}

internal sealed class AlertasDeReporte(GestionDeBecasDbContext db, UnidadDeTrabajo unidad,
    INotificador notificador, OpcionesDeAlertas opciones) : IAlertasDeReporte
{
    public Task<PausaHistorica[]> Historicas(Guid beca, CancellationToken ct) =>
        db.Set<Domain.CicloDeVida.Becas.SolicitudDePausa>().AsNoTracking()
            .Where(p => p.BecaId == beca && p.AplicadaEn != null && p.ReactivadaEn != null)
            .Select(p => new PausaHistorica(p.AplicadaEn!.Value, p.Fin, p.ReactivadaEn!.Value))
            .ToArrayAsync(ct);

    public async Task Incidencia(CandidatoDeReporte c, string causa, DateTimeOffset ahora, CancellationToken ct)
    {
        await unidad.IniciarTransaccionAsync(ct);
        await Bloquear(c, ct);
        await Informar(c, causa, ahora, ct);
        await unidad.ConfirmarAsync(ct);
    }

    Task<int> Bloquear(CandidatoDeReporte c, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM becas WHERE id={c.BecaId} FOR UPDATE", ct);

    async Task Informar(CandidatoDeReporte c, string causa, DateTimeOffset ahora, CancellationToken ct)
    {
        var clave = $"{c.Id}:{causa}";
        const string tipo = "ConfiguracionDeReporteAcademicoFaltante";
        if (!await db.OutboxMensajes.AnyAsync(m => m.Tipo == tipo && m.Correlacion == clave, ct))
            notificador.Encolar(tipo, clave, ahora, new { c.ProgramaId, c.BecaId, periodoAcademicoId = c.PeriodoId, causa, destinatario = "Direccion" });
    }

    public async Task Registrar(CandidatoDeReporte c, DateOnly dia, DateTimeOffset ahora, int intervalo,
        ConfiguracionAcademica? config, CancellationToken ct)
    {
        await unidad.IniciarTransaccionAsync(ct);
        await Bloquear(c, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM seguimientos_academicos WHERE id={c.Id} FOR UPDATE", ct);
        var b = await db.Becas.AsNoTracking().SingleAsync(x => x.Id == c.BecaId, ct);
        var f = await db.Set<SeguimientoFila>().SingleAsync(x => x.Id == c.Id, ct);
        if (b.Estado is not ("Activa" or "Renovada" or "Suspendida") || b.TipoSuspension != c.Tipo ||
            b.SuspendidaEn != c.InicioPausa || b.FinDePausa != c.FinPausa || f.BecaId != b.Id || f.PeriodoAcademicoId != c.PeriodoId)
        {
            await unidad.RevertirAsync(ct);
            return;
        }
        var datos = await db.Set<ReporteFila>().Where(r => r.SeguimientoId == c.Id && r.EsVigente).Select(r => r.Datos).SingleOrDefaultAsync(ct);
        var s = new SeguimientoAcademico(f.Id, b.Id, c.PeriodoId, f.Periodo, f.Limite,
            datos == null ? [] : [JsonSerializer.Deserialize<ReporteAcademico>(datos)!]);
        if (s.Vigente?.Estado is "Recibido" or "Evaluado" || await db.Database.SqlQuery<bool>($"""
            SELECT EXISTS(SELECT 1 FROM reportes_academicos_certificados WHERE beca_id={b.Id}
            AND periodo_academico_id={c.PeriodoId} AND version>{f.VersionCertificada}) AS "Value"
            """).SingleAsync(ct))
        {
            await unidad.RevertirAsync(ct);
            return;
        }
        var historial = db.Set<AvisoFila>().Where(a => a.SeguimientoId == c.Id);
        var ultimo = await historial.OrderByDescending(a => a.Dia).FirstOrDefaultAsync(ct);
        var propuesta = await db.Set<ConsecuenciaPropuesta>().AnyAsync(p => p.SeguimientoId == c.Id && p.Origen == "ReporteNoEntregado", ct);
        if (ultimo != null)
            s.RestaurarAvisos(ultimo.Dia, ultimo.NumeroDeAviso, ultimo.EventoId, propuesta);
        if (config != null)
            await historial.Where(a => a.CoordinadorId == null).ExecuteUpdateAsync(x => x.SetProperty(a => a.CoordinadorId, config.CoordinadorId), ct);
        if (s.CorrespondeAviso(dia, intervalo))
        {
            var evento = s.Avisar(dia, intervalo, ahora, b.BecarioId, b.PersonaId, b.ProgramaId, config?.CoordinadorId);
            ultimo = new AvisoFila { Id = Guid.NewGuid(), SeguimientoId = c.Id, BecaId = b.Id, PeriodoAcademicoId = c.PeriodoId,
                Dia = dia, NumeroDeAviso = evento.Contenido.NumeroDeAviso, DiasDeAtraso = evento.Contenido.DiasDeAtraso,
                Instante = ahora, EventoId = evento.EventoId, CoordinadorId = config?.CoordinadorId };
            db.Add(ultimo);
            db.RegistrarAgregado(s);
            f.Version++;
            if (config == null) await Informar(c, "Coordinador", ahora, ct);
        }
        if (ultimo?.NumeroDeAviso >= 3 && !propuesta)
        {
            if (s.Proponer(config?.ConsecuenciaPorReporteNoEntregado) is { } p)
            {
                db.Add(p with { PropuestaEn = ahora });
                notificador.Encolar("ConsecuenciaPorReporteNoEntregadoPropuesta", b.Id.ToString(), ahora,
                    new { becaId = b.Id, periodoAcademicoId = c.PeriodoId, f.Periodo, b.ProgramaId, config!.CoordinadorId,
                        propuestaId = p.Id, consecuencia = p.Consecuencia.ToString(), enlace = Enlace(b.Id) });
            }
            else if (config != null) await Informar(c, "Consecuencia", ahora, ct);
        }
        await unidad.ConfirmarAsync(ct);
        db.ChangeTracker.Clear();
    }

    string Enlace(Guid beca) => $"{opciones.UrlBase?.TrimEnd('/') ?? "/becas"}/{beca}";

    public async Task Resumir(DateTimeOffset ahora, CancellationToken ct)
    {
        await unidad.IniciarTransaccionAsync(ct);
        var pendientes = await db.Set<AvisoFila>().FromSqlRaw("""
            SELECT * FROM avisos_de_reporte WHERE evento_resumen_id IS NULL AND coordinador_id IS NOT NULL
            ORDER BY id FOR UPDATE
            """).ToListAsync(ct);
        foreach (var grupo in pendientes.GroupBy(a => new { a.CoordinadorId, a.Dia }))
        {
            var ids = grupo.Select(a => a.Id).ToArray();
            var becas = await (from a in db.Set<AvisoFila>()
                join b in db.Becas on a.BecaId equals b.Id
                join f in db.Set<SeguimientoFila>() on a.SeguimientoId equals f.Id
                where ids.Contains(a.Id)
                select new { a.BecaId, b.BecarioId, b.ProgramaId, a.PeriodoAcademicoId, f.Periodo,
                    fechaLimiteDeEntrega = f.Limite, a.DiasDeAtraso, a.NumeroDeAviso,
                    propuestaId = db.Set<ConsecuenciaPropuesta>()
                        .Where(p => p.SeguimientoId == a.SeguimientoId && p.Origen == "ReporteNoEntregado")
                        .Select(p => (Guid?)p.Id).FirstOrDefault() }).ToListAsync(ct);
            var evento = notificador.Encolar("ResumenDeReportesAcademicosNoEntregados", grupo.Key.CoordinadorId.ToString()!,
                ahora, new { grupo.Key.CoordinadorId, grupo.Key.Dia, becas = becas.Select(x => new { x.BecaId, x.BecarioId,
                    x.ProgramaId, x.PeriodoAcademicoId, x.Periodo, x.fechaLimiteDeEntrega, x.DiasDeAtraso, x.NumeroDeAviso,
                    enlace = Enlace(x.BecaId), x.propuestaId }) });
            foreach (var a in grupo) a.EventoResumenId = evento;
        }
        await unidad.ConfirmarAsync(ct);
    }
}
