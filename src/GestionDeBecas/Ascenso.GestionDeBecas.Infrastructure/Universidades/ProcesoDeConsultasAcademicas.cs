using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Text.Json;

namespace Ascenso.GestionDeBecas.Infrastructure.Universidades;

public sealed class ProcesoDeConsultasAcademicas(GestionDeBecasDbContext db, IServiceScopeFactory scopes,
    IConfiguracionDelPrograma programas, IIdentificacionAcademica identidad, ConsultarReportesDeUniversidades consultas,
    CertificacionAcademica certificacion, UnidadDeTrabajo unidad, IReloj reloj,
    ILogger<ProcesoDeConsultasAcademicas> log, TimeZoneInfo? zona = null)
{
    private DateOnly Hoy => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.Ahora,
        zona ?? TimeZoneInfo.FindSystemTimeZoneById("America/Caracas")).DateTime);

    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    [AutomaticRetry(Attempts = 0)]
    public async Task Ejecutar(CancellationToken ct)
    {
        var ids = await db.Set<SeguimientoFila>().Where(x => !x.SinCertificacion && !x.RetiroInformado)
            .Select(x => x.Id).ToArrayAsync(ct);
        await Parallel.ForEachAsync(ids, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct }, async (id, token) =>
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ProcesoDeConsultasAcademicas>().Procesar(id, token);
            }
            catch (Exception) when (!token.IsCancellationRequested)
            {
                log.LogWarning("No se pudo procesar la consulta académica del seguimiento {Id}", id);
            }
        });
    }

    private async Task Procesar(Guid id, CancellationToken ct)
    {
        var s = await db.Set<SeguimientoFila>().AsNoTracking().SingleAsync(x => x.Id == id, ct);
        var b = await db.Becas.AsNoTracking().SingleOrDefaultAsync(x => x.Id == s.BecaId && x.PeriodoAcademicoId == s.PeriodoAcademicoId
            && (x.Estado == "Activa" || x.Estado == "Renovada" || x.Estado == "Suspendida"), ct);
        if (b == null) return;
        var json = await db.Database.SqlQuery<string>($"""
            SELECT datos::text AS "Value" FROM reportes_academicos_certificados
            WHERE beca_id={b.Id} AND periodo_academico_id={s.PeriodoAcademicoId} AND version>{s.VersionCertificada}
            """).SingleOrDefaultAsync(ct);
        if (json != null)
        {
            var r = JsonSerializer.Deserialize<ReporteAcademicoCertificado>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            await certificacion.RegistrarAsync(b.Id, s.PeriodoAcademicoId, r, ct);
            return;
        }
        if (s.VersionCertificada > 0) return;
        var hoy = Hoy;
        if (await db.Set<ConsultaUniversitaria>().AnyAsync(x => x.BecaId == b.Id && x.PeriodoId == s.PeriodoAcademicoId &&
            x.Dia == hoy && (x.Proxima == null || x.Proxima > reloj.Ahora), ct)) return;
        var programa = await programas.Obtener(b.ProgramaId, b.UniversidadId, ct);
        if (programa.EsFallo || !programa.Valor.IntercambioDeDatosHabilitado || !programa.Valor.ConvenioVigente) return;
        var c = programa.Valor;
        var doc = await identidad.Obtener(b.OfertaId, b.ProgramaId, ct);
        if (string.IsNullOrWhiteSpace(doc) || doc == "—") return;
        var q = await Reservar(b.Id, s.PeriodoAcademicoId, ct);
        if (q == null) return;
        var (resultado, espera) = await consultas.Consultar(b.UniversidadId, doc, s.Periodo, c, q.Intentos, ct);
        if (espera != null)
        {
            q.Estado = "Reintento";
            q.Proxima = reloj.Ahora + espera;
            await db.SaveChangesAsync(ct);
            return;
        }
        await Finalizar(q, c, resultado, ct);
    }

    internal async Task<ConsultaUniversitaria?> Reservar(Guid beca, Guid periodo, CancellationToken ct)
    {
        var hoy = Hoy;
        var ahora = reloj.Ahora;
        var filas = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO consultas_academicas_universitarias AS q(id,beca_id,periodo_id,dia,intentos,proxima,estado)
            VALUES({Guid.NewGuid()},{beca},{periodo},{hoy},1,{ahora.AddMinutes(5)},'Reservada')
            ON CONFLICT(beca_id,periodo_id,dia) DO UPDATE SET
            intentos=q.intentos+1,proxima=excluded.proxima,estado='Reservada'
            WHERE q.proxima <= {ahora}
            """, ct);
        return filas == 0 ? null : await db.Set<ConsultaUniversitaria>().SingleAsync(x => x.BecaId == beca && x.PeriodoId == periodo && x.Dia == hoy, ct);
    }

    internal async Task Finalizar(ConsultaUniversitaria q, ConfiguracionAcademica c, RespuestaAcademica resultado, CancellationToken ct)
    {
        var b = await db.Becas.AsNoTracking().SingleAsync(x => x.Id == q.BecaId, ct);
        q.Proxima = null;
        q.Estado = resultado.Estado.ToString();
        if (resultado.Reporte is { } e)
        {
            var o = e.Original;
            var d = o.Datos;
            var valores = new Dictionary<string, ValorAcademico>();
            foreach (var (k, v) in d.Valores)
            {
                valores[k] = c.Condiciones.FirstOrDefault(x => x.Nombre == k)?.TipoDeDato switch
                {
                    1 when decimal.TryParse(v, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) => new(Numero: n),
                    2 when bool.TryParse(v, out var si) => new(SiNo: si),
                    3 => new(Archivo: v),
                    _ => new(Texto: v)
                };
            }
            var r = new ReporteAcademicoCertificado(o.Version, b.UniversidadId, d.Promedio!.Value, o.EscalaMaxima,
                d.Aprobadas!.Value, d.Reprobadas!.Value, d.Matricula == "Inscrito", o.Referencia, valores, d.Matricula);
            if (await certificacion.RegistrarAsync(b.Id, q.PeriodoId, r, ct, c)) return;
            db.Attach(q);
            q.Estado = nameof(EstadoConsulta.Invalida);
            db.Entry(q).State = EntityState.Modified;
        }
        await unidad.IniciarTransaccionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM becas WHERE id={b.Id} FOR UPDATE", ct);
        var fila = await db.Set<SeguimientoFila>().SingleAsync(x => x.BecaId == q.BecaId && x.PeriodoAcademicoId == q.PeriodoId, ct);
        if (fila.VersionCertificada == 0 && q.Estado != nameof(EstadoConsulta.Configuracion))
        {
            var s = new SeguimientoAcademico(fila.Id, b.Id, q.PeriodoId, fila.Periodo, fila.Limite, []);
            var h = new HechoUniversitario(b.Id, b.BecarioId, b.PersonaId, b.ProgramaId, b.UniversidadId, q.PeriodoId,
                fila.Periodo, c.CoordinadorId, reloj.Ahora, [], null);
            var decision = ContextoDeDecision.Crear(b.UniversidadId, "Universidad", h.Instante, "Consulta académica").Valor;
            switch (q.Estado)
            {
                case nameof(EstadoConsulta.Retiro):
                    fila.RetiroInformado = true;
                    s.RegistrarRetiroInformado(decision, h);
                    break;
                case nameof(EstadoConsulta.Desconocido):
                    fila.SinCertificacion = true;
                    s.Incidencia(new BecarioNoReconocidoPorUniversidad(s.Id, decision, h));
                    break;
                case nameof(EstadoConsulta.Invalida):
                    db.Add(new RevisionUniversitaria { ConsultaId = q.Id, Respuesta = ProveedorAcademico.ParaRevision(resultado.ParaRevision), RecibidaEn = h.Instante });
                    s.Incidencia(new DatosAcademicosInvalidosRecibidos(s.Id, decision, h));
                    break;
                case nameof(EstadoConsulta.Fallo):
                    s.Incidencia(new ConsultaAUniversidadFallida(s.Id, decision, h));
                    break;
            }
            db.RegistrarAgregado(s);
        }
        await unidad.ConfirmarAsync(ct);
    }
}
