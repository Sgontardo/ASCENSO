using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

public sealed class RankingEmitidoRegistro
{
    public Guid CicloId { get; set; }
    public DateTimeOffset? ReservaDesde { get; set; }
    public DateTimeOffset? EmitidoEn { get; set; }
}

internal sealed class AnulacionPersistencia(PostulacionesDbContext db, IReloj reloj, IRankingEmitido ranking,
    IConflictosDeInteres conflictos) : IAnulacionNoElegible, IEmisionDeRanking
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Error EmisionEnCurso = Error.Conflicto("Anulacion.EmisionEnCurso",
        "La emisión del ranking del ciclo está en curso.");
    private static readonly Error RankingNoDisponible = Error.ServicioNoDisponible("Anulacion.RankingNoDisponible",
        "No se pudo comprobar el estado del ranking. Intenta nuevamente.");

    public async Task<EstadoDeAnulacion> DisponibilidadAsync(Guid ciclo, CancellationToken ct)
    {
        var estado = await ComprobarRankingAsync(ciclo, ct);
        return new(estado.EsExitoso, estado.EsFallido ? estado.Error.Mensaje : null);
    }

    public async Task<Result<AnulacionConfirmada>> AnularAsync(Guid id, Guid coordinador, SolicitudDeAnulacion solicitud,
        CancellationToken ct)
    {
        var inicial = await db.Postulaciones.AsNoTracking().Where(p => p.Id == id)
            .Select(p => new { p.CicloId, p.Version }).SingleOrDefaultAsync(ct);
        if (inicial is null) return VerificarDocumentos.NoEncontrado;

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await BloquearCicloAsync(inicial.CicloId, ct);
        await VerificacionPersistencia.BloquearConflictosAsync(db, coordinador, ct);
        if (!await PostulacionesPersistencia.BloquearFilaAsync(db, id, null, ct)) return VerificarDocumentos.NoEncontrado;
        var fila = await db.Postulaciones.SingleAsync(p => p.Id == id, ct);
        var cuenta = await db.Postulantes.Where(p => p.Id == fila.PostulanteId).Select(p => p.CuentaId).SingleAsync(ct);
        if (await conflictos.ExisteAsync(coordinador, fila.PostulanteId, cuenta, ct)) return VerificarDocumentos.Conflicto;
        if (fila.Version != (solicitud.Version ?? inicial.Version))
            return Error.Conflicto("Anulacion.ExpedienteModificado", "El expediente cambió. Actualiza la consulta antes de volver a intentar.");
        if (fila.Estado != EstadoPostulacion.NoElegible) return PoliticaAnulacionNoElegible.NoEsNoElegible;
        var destino = solicitud.Destino switch
        {
            "Admitir" => DestinoDeAnulacion.Admitir,
            "Reabrir" => DestinoDeAnulacion.Reabrir,
            _ => default
        };
        var entrada = PoliticaAnulacionNoElegible.Validar(solicitud.Justificacion, destino, solicitud.FechaLimite, reloj.AhoraUtc);
        if (entrada.EsFallido) return entrada.Error;

        var permiso = await ComprobarRankingAsync(fila.CicloId, ct);
        if (permiso.EsFallido) return permiso.Error;
        var post = PostulacionesPersistencia.Restaurar(fila);
        var pendientes = post.MotivoNoElegible?.Documentos ?? [];
        var ahora = reloj.AhoraUtc;
        var resultado = post.AnularNoElegible(entrada.Valor, destino, solicitud.FechaLimite, coordinador, false, ahora);
        if (resultado.EsFallido) return resultado.Error;

        fila.Estado = post.Estado;
        fila.FechaLimitePropia = post.FechaLimitePropia;
        fila.MotivoNoElegible = null;
        PostulacionesPersistencia.AgregarCambioDeEstado(db, id, post.UltimoCambio!);
        Registrar(fila, coordinador, ahora, "ResultadoNoElegibleAnulado", new
        {
            postulacionId = id, fila.CicloId, fila.ProgramaId, personaId = fila.PostulanteId, fila.PostulanteId, fila.Numero,
            coordinadorId = coordinador, justificacion = resultado.Valor, destino = destino.ToString(),
            estadoAnterior = EstadoPostulacion.NoElegible.ToString(), estadoNuevo = post.Estado.ToString(),
            fechaNueva = post.FechaLimitePropia, fechaLimiteSubsanacion = post.FechaLimitePropia, documentos = pendientes
        });
        if (destino == DestinoDeAnulacion.Admitir)
            Registrar(fila, coordinador, ahora, "PostulacionEnEvaluacion", new
            {
                postulacionId = id, fila.CicloId, fila.ProgramaId, personaId = fila.PostulanteId, fila.PostulanteId, fila.Numero,
                documentosSinRevisar = Array.Empty<string>(), porAnulacion = true
            });
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
        return new AnulacionConfirmada(fila.Estado.ToString(), fila.FechaLimitePropia);
    }

    public async Task<Result<bool>> ReservarAsync(Guid ciclo, Guid programa, IReadOnlyList<Guid> postulaciones, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await BloquearCicloAsync(ciclo, ct);
        var datos = await db.Ciclos.AsNoTracking().SingleOrDefaultAsync(c => c.Id == ciclo && c.ProgramaId == programa, ct);
        if (datos is null) return VerificarDocumentos.NoEncontrado;
        var registro = await db.RankingsEmitidos.FindAsync([ciclo], ct);
        if (registro?.EmitidoEn is not null) return PoliticaAnulacionNoElegible.RankingEmitido;
        if (!datos.SubsanacionProcesada || await db.Postulaciones.AnyAsync(p => p.CicloId == ciclo &&
                p.Estado == EstadoPostulacion.EnVerificacion, ct))
            return Error.Conflicto("Emision.SubsanacionPendiente", "Espera a que se resuelvan las subsanaciones del ciclo.");
        var expedientes = await db.Postulaciones.Where(p => p.CicloId == ciclo && p.Estado == EstadoPostulacion.EnEvaluacion)
            .Select(p => p.Id).ToListAsync(ct);
        if (!expedientes.ToHashSet().SetEquals(postulaciones))
            return Error.Conflicto("Emision.PostulacionesDesactualizadas", "Las postulaciones del ciclo cambiaron. Actualiza y vuelve a consolidar el ranking.");
        if (registro is null)
            db.RankingsEmitidos.Add(new() { CicloId = ciclo, ReservaDesde = reloj.AhoraUtc });
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
        return true;
    }

    public async Task<bool> RegistrarAsync(Guid evento, Guid ciclo, Guid programa, DateTimeOffset emitidoEn, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await BloquearCicloAsync(ciclo, ct);
        if (!await db.Ciclos.AnyAsync(c => c.Id == ciclo && c.ProgramaId == programa, ct)) return false;
        var nuevo = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO postulaciones.eventos_procesados (evento_id, procesado_en)
            VALUES ({evento}, {reloj.AhoraUtc}) ON CONFLICT (evento_id) DO NOTHING
            """, ct);
        if (nuevo != 0)
        {
            var registro = await db.RankingsEmitidos.FindAsync([ciclo], ct);
            if (registro is null) db.RankingsEmitidos.Add(new() { CicloId = ciclo, EmitidoEn = emitidoEn });
            else registro.EmitidoEn ??= emitidoEn;
            await db.SaveChangesAsync(ct);
        }
        await transaccion.CommitAsync(ct);
        return true;
    }

    private async Task<Result> ComprobarRankingAsync(Guid ciclo, CancellationToken ct)
    {
        var registro = await db.RankingsEmitidos.AsNoTracking().SingleOrDefaultAsync(r => r.CicloId == ciclo, ct);
        if (registro?.EmitidoEn is not null) return Result.Fallo(PoliticaAnulacionNoElegible.RankingEmitido);
        try
        {
            if (await ranking.ConsultarAsync(ciclo, ct)) return Result.Fallo(PoliticaAnulacionNoElegible.RankingEmitido);
            return registro?.ReservaDesde is not null ? Result.Fallo(EmisionEnCurso) : Result.Exito();
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is (HttpRequestException or OperationCanceledException or JsonException))
        {
            return Result.Fallo(registro?.ReservaDesde is not null ? EmisionEnCurso : RankingNoDisponible);
        }
    }

    private Task BloquearCicloAsync(Guid ciclo, CancellationToken ct) => db.Database.ExecuteSqlInterpolatedAsync($"""
        SELECT id FROM postulaciones.ciclos WHERE id = {ciclo} FOR UPDATE
        """, ct);

    private void Registrar(PostulacionRegistro fila, Guid coordinador, DateTimeOffset ahora, string evento, object datos)
    {
        var id = Guid.NewGuid();
        var cuerpo = JsonSerializer.Serialize(datos, Json);
        db.Bitacora.Add(new() { Id = id, Entidad = nameof(Postulacion), EntidadId = fila.Id, Actor = coordinador.ToString(),
            Evento = evento, DatosJson = cuerpo, OcurridoEn = ahora });
        db.Outbox.Add(new() { EventoId = id, Actor = coordinador.ToString(), Nombre = evento, ProgramaId = fila.ProgramaId,
            PersonaId = fila.PostulanteId, OcurridoEn = ahora, DatosJson = cuerpo });
    }
}
