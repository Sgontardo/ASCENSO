using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

internal sealed class PersistenciaDeCierre(PostulacionesDbContext db, IServiceScopeFactory alcances, IReloj reloj)
    : IPersistenciaDeCierre
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<CicloParaCierre?> ObtenerAsync(Guid cicloId, CancellationToken ct) =>
        db.Ciclos.AsNoTracking().Where(c => c.Id == cicloId)
            .Select(c => new CicloParaCierre(c.Id, c.ProgramaId, c.Estado, c.CierreProcesado, c.LimiteSubsanacion))
            .SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Guid>> CiclosPendientesAsync(CancellationToken ct) =>
        await db.Ciclos.AsNoTracking().Where(c => c.Estado == EstadoCiclo.Cerrado && !c.CierreProcesado)
            .OrderBy(c => c.Cierre).ThenBy(c => c.Id).Select(c => c.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> PostulacionesPendientesAsync(Guid cicloId, int limite, CancellationToken ct) =>
        await Pendientes(cicloId).OrderBy(p => p.Id).Select(p => p.Id).Take(limite).ToListAsync(ct);

    public async Task ProcesarPostulacionAsync(CicloParaCierre ciclo, Guid postulacionId, CancellationToken ct)
    {
        if (ciclo.Estado != EstadoCiclo.Cerrado || ciclo.Procesado) return;

        await using var alcance = alcances.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        await using var transaccion = await contexto.Database.BeginTransactionAsync(ct);
        if (!await PostulacionesPersistencia.BloquearFilaAsync(contexto, postulacionId, null, ct)) return;
        var fila = await contexto.Postulaciones.SingleOrDefaultAsync(
            p => p.Id == postulacionId && p.CicloId == ciclo.Id, ct);
        if (fila is null) return;

        var postulacion = PostulacionesPersistencia.Restaurar(fila);
        var ahora = reloj.AhoraUtc;
        var enVerificacion = postulacion.PasarAVerificacion(ciclo.Estado, ahora);
        if (!enVerificacion && !postulacion.DejarSinEfecto(ciclo.Estado, ahora)) return;

        var cambio = postulacion.UltimoCambio!;
        fila.Estado = cambio.Nuevo;
        PostulacionesPersistencia.AgregarCambioDeEstado(contexto, fila.Id, cambio);
        var evento = enVerificacion ? "PostulacionEnVerificacion" : "PostulacionSinEfecto";
        var datos = enVerificacion
            ? JsonSerializer.Serialize(new { postulacionId = fila.Id, fila.Numero, fila.CicloId, fila.ProgramaId,
                personaId = fila.PostulanteId, postulanteId = fila.PostulanteId, fechaLimiteSubsanacion = ciclo.LimiteSubsanacion }, Json)
            : JsonSerializer.Serialize(new { postulacionId = fila.Id, fila.CicloId, fila.ProgramaId,
                personaId = fila.PostulanteId }, Json);
        var id = Guid.NewGuid();
        contexto.Bitacora.Add(new BitacoraRegistro
        {
            Id = id, Evento = evento, Actor = cambio.Actor, Entidad = nameof(Postulacion), EntidadId = fila.Id,
            DatosJson = datos, OcurridoEn = ahora
        });
        contexto.Outbox.Add(new OutboxRegistro
        {
            EventoId = id, Nombre = evento, Actor = cambio.Actor, ProgramaId = fila.ProgramaId, PersonaId = fila.PostulanteId,
            DatosJson = datos, OcurridoEn = ahora
        });
        await contexto.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
    }

    public async Task ConfirmarResumenAsync(Guid cicloId, Guid coordinadorId, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var bloqueados = await db.Database.SqlQuery<Guid>($"""
            SELECT id AS "Value" FROM postulaciones.ciclos WHERE id = {cicloId} FOR UPDATE
            """).ToListAsync(ct);
        if (bloqueados.Count == 0) return;
        var fila = await db.Ciclos.SingleAsync(c => c.Id == cicloId, ct);
        if (fila.Estado != EstadoCiclo.Cerrado || fila.CierreProcesado || await Pendientes(cicloId).AnyAsync(ct))
            return;

        // Contar las transiciones registradas mantiene los totales al reanudar o si una postulación ya avanzó.
        var delCiclo = db.Postulaciones.AsNoTracking().Where(p => p.CicloId == cicloId);
        var cambios = db.CambiosDePostulacion.AsNoTracking().Where(c => c.Actor == Postulacion.ActorDeCierre
            && delCiclo.Any(p => p.Id == c.PostulacionId));
        var verificadas = cambios.Where(c => c.Anterior == EstadoPostulacion.Recibida
            && c.Nuevo == EstadoPostulacion.EnVerificacion).Select(c => c.PostulacionId).Distinct();
        var totales = new TotalesDeCierre(await verificadas.CountAsync(ct),
            await cambios.Where(c => c.Anterior == EstadoPostulacion.EnPreparacion && c.Nuevo == EstadoPostulacion.SinEfecto)
                .Select(c => c.PostulacionId).Distinct().CountAsync(ct),
            await delCiclo.CountAsync(p => p.Estado == EstadoPostulacion.Retirada && !verificadas.Contains(p.Id), ct),
            await delCiclo.CountAsync(p => p.RecibidaEn != null, ct));
        var ciclo = RepositorioDeCiclos.Restaurar(fila);
        if (!ciclo.MarcarCierreProcesado(coordinadorId, totales, reloj.AhoraUtc)) return;

        // Solo esta transacción produce el evento de integración con el resumen definitivo.
        var resumen = ciclo.ExtraerEventos().OfType<ResumenDeCicloProcesado>().Single();
        fila.CierreProcesado = ciclo.CierreProcesado;
        fila.TotalesCierre = JsonSerializer.Serialize(resumen.Totales, Json);
        db.Outbox.Add(new OutboxRegistro
        {
            EventoId = resumen.EventoId, Nombre = nameof(CicloDePostulacionCerrado), Actor = Postulacion.ActorDeCierre,
            ProgramaId = resumen.ProgramaId, OcurridoEn = resumen.OcurridoEn, DatosJson = JsonSerializer.Serialize(new
            {
                resumen.CicloId, resumen.ProgramaId, resumen.CoordinadorId, totales.TotalEnVerificacion,
                totales.TotalSinEfecto, totales.TotalRetiradas, totales.TotalRecibidas, totales.SinEnvios
            }, Json)
        });
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
    }

    private IQueryable<PostulacionRegistro> Pendientes(Guid cicloId) => db.Postulaciones.AsNoTracking()
        .Where(p => p.CicloId == cicloId && (p.Estado == EstadoPostulacion.Recibida || p.Estado == EstadoPostulacion.EnPreparacion));
}
