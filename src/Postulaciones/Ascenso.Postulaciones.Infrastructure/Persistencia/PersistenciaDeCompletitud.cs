using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

internal sealed class PersistenciaDeCompletitud(PostulacionesDbContext db, IServiceScopeFactory alcances, IReloj reloj)
    : IPersistenciaDeCompletitud
{
    private const string EnEvaluacion = "PostulacionEnEvaluacion";
    private const string NoElegible = "PostulacionNoElegible";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<CicloPendienteDeCompletitud>> CiclosVencidosAsync(DateTimeOffset ahora, CancellationToken ct) =>
        await db.Ciclos.AsNoTracking()
            .Where(c => c.Estado == EstadoCiclo.Cerrado && c.CierreProcesado && !c.SubsanacionProcesada && c.LimiteSubsanacion <= ahora)
            .OrderBy(c => c.LimiteSubsanacion).ThenBy(c => c.Id)
            .Select(c => new CicloPendienteDeCompletitud(c.Id, c.ProgramaId)).ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> PendientesAsync(Guid? ciclo, DateTimeOffset ahora, int lote, CancellationToken ct) =>
        await Candidatas(ciclo, ahora).OrderBy(p => p.Id).Select(p => p.Id).Take(lote).ToListAsync(ct);

    private IQueryable<PostulacionRegistro> Candidatas(Guid? ciclo, DateTimeOffset ahora) =>
        from p in db.Postulaciones.AsNoTracking()
        join c in db.Ciclos.AsNoTracking() on p.CicloId equals c.Id
        where p.Estado == EstadoPostulacion.EnVerificacion && c.Estado == EstadoCiclo.Cerrado && c.CierreProcesado
            && (ciclo == null ? p.FechaLimitePropia != null && p.FechaLimitePropia <= ahora
                : c.Id == ciclo && !c.SubsanacionProcesada && p.FechaLimitePropia == null && c.LimiteSubsanacion <= ahora)
        select p;

    public async Task ResolverAsync(Guid id, bool plazoPropio, CancellationToken ct)
    {
        await using var alcance = alcances.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        await using var transaccion = await contexto.Database.BeginTransactionAsync(ct);
        if (!await PostulacionesPersistencia.BloquearFilaAsync(contexto, id, null, ct)) return;
        var fila = await contexto.Postulaciones.Include(p => p.Documentos)
            .ThenInclude(d => d.Versiones.Where(v => v.Vigente)).SingleAsync(p => p.Id == id, ct);
        var ciclo = await contexto.Ciclos.AsNoTracking().SingleAsync(c => c.Id == fila.CicloId, ct);
        if (ciclo.Estado != EstadoCiclo.Cerrado || !ciclo.CierreProcesado ||
            plazoPropio != fila.FechaLimitePropia.HasValue || !plazoPropio && ciclo.SubsanacionProcesada) return;

        var ahora = reloj.AhoraUtc;
        var post = PostulacionesPersistencia.Restaurar(fila);
        var resultado = PoliticaCompletitudDocumental.Evaluar(fila.Documentos.Where(d => d.Obligatorio)
            .OrderBy(d => d.Tipo).Select(d => new EstadoDeObligatorio(d.Tipo, d.Versiones.SingleOrDefault()?.Estado)));
        if (!post.ResolverCompletitud(resultado, fila.FechaLimitePropia ?? ciclo.LimiteSubsanacion, ahora)) return;

        fila.Estado = post.Estado;
        fila.MotivoNoElegible = resultado.Motivo is null ? null : JsonSerializer.Serialize(resultado.Motivo, Json);
        PostulacionesPersistencia.AgregarCambioDeEstado(contexto, id, post.UltimoCambio!);
        var evento = resultado.Motivo is null ? EnEvaluacion : NoElegible;
        var datos = JsonSerializer.Serialize(new
        {
            postulacionId = id, fila.CicloId, fila.ProgramaId, personaId = fila.PostulanteId, fila.PostulanteId, fila.Numero,
            motivo = resultado.Motivo?.Motivo, documentos = resultado.Motivo?.Documentos,
            resultado.DocumentosSinRevisar, plazoPropio
        }, Json);
        var eventoId = Guid.NewGuid();
        contexto.Bitacora.Add(new BitacoraRegistro { Id = eventoId, Entidad = nameof(Postulacion), EntidadId = id,
            Actor = Postulacion.ActorDeCierre, Evento = evento, DatosJson = datos, OcurridoEn = ahora });
        contexto.Outbox.Add(new OutboxRegistro { EventoId = eventoId, Actor = Postulacion.ActorDeCierre, Nombre = evento,
            ProgramaId = fila.ProgramaId, PersonaId = fila.PostulanteId, OcurridoEn = ahora, DatosJson = datos });
        await contexto.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
    }

    public async Task ConfirmarResumenAsync(Guid cicloId, Guid coordinador, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var ids = await db.Database.SqlQuery<Guid>($"""
            SELECT id AS "Value" FROM postulaciones.ciclos WHERE id = {cicloId} FOR UPDATE
            """).ToListAsync(ct);
        if (ids.Count == 0) return;
        var ciclo = await db.Ciclos.SingleAsync(c => c.Id == cicloId, ct);
        var ahora = reloj.AhoraUtc;
        if (ciclo.Estado != EstadoCiclo.Cerrado || !ciclo.CierreProcesado || ciclo.SubsanacionProcesada ||
            ciclo.LimiteSubsanacion > ahora || await Candidatas(cicloId, ahora).AnyAsync(ct)) return;

        var historia = await (from b in db.Bitacora.AsNoTracking()
                             join p in db.Postulaciones.AsNoTracking() on b.EntidadId equals p.Id
                             where p.CicloId == cicloId && b.Entidad == nameof(Postulacion)
                                 && (b.Evento == EnEvaluacion || b.Evento == NoElegible)
                             select new { b.Evento, b.DatosJson }).ToListAsync(ct);
        var resultados = historia.Select(h => (h.Evento, Datos: JsonSerializer.Deserialize<ResultadoRegistrado>(h.DatosJson, Json)))
            .Where(h => h.Datos?.PlazoPropio == false).ToArray();
        var sinRevisar = resultados.Where(h => h.Evento == EnEvaluacion && h.Datos!.DocumentosSinRevisar?.Length > 0)
            .Select(h => new { h.Datos!.PostulacionId, Documentos = h.Datos.DocumentosSinRevisar })
            .OrderBy(x => x.PostulacionId).ToArray();
        ciclo.SubsanacionProcesada = true;
        db.Outbox.Add(new OutboxRegistro
        {
            EventoId = Guid.NewGuid(), Nombre = "CompletitudDelCicloResuelta", Actor = Postulacion.ActorDeCierre,
            ProgramaId = ciclo.ProgramaId, OcurridoEn = ahora, DatosJson = JsonSerializer.Serialize(new
            {
                cicloId, ciclo.ProgramaId, coordinadorId = coordinador,
                totalEnEvaluacion = resultados.Count(h => h.Evento == EnEvaluacion),
                totalNoElegible = resultados.Count(h => h.Evento == NoElegible), documentosSinRevisar = sinRevisar
            }, Json)
        });
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
    }

    private sealed record ResultadoRegistrado(Guid PostulacionId, bool? PlazoPropio, string[]? DocumentosSinRevisar);
}
