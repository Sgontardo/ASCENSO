using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;

public sealed partial class EmisionDeEnsayo : Application.Seguimiento.IIdentificacionAcademica
{
    public async Task<HttpStatusCode> RechazarCompromisoAsync(Guid id, Guid coordinador, string? motivo, CancellationToken ct)
    {
        motivo = motivo?.Trim();
        if (string.IsNullOrEmpty(motivo) || motivo.Length > 1000) return HttpStatusCode.BadRequest;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var compromiso = await BloquearCompromisoAsync(id, porBeca: false, ct);
        if (compromiso is null) return HttpStatusCode.NotFound;
        var autorizado = await AutorizarRevisionAsync(compromiso.ProgramaId, compromiso.PostulanteId, coordinador, ct);
        if (autorizado != HttpStatusCode.NoContent) return autorizado;
        if (compromiso.Estado != "EnRevision") return HttpStatusCode.Conflict;
        var ahora = reloj.Ahora;
        var revisadas = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE versiones_del_compromiso SET resultado = 'Rechazada', motivo_de_rechazo = {motivo},
                revisada_por = {coordinador}, revisada_en = {ahora}
            WHERE compromiso_id = {id} AND resultado IS NULL AND numero =
                (SELECT MAX(numero) FROM versiones_del_compromiso WHERE compromiso_id = {id})
            """, ct);
        if (revisadas != 1) return HttpStatusCode.Conflict;

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE compromisos_del_becario SET estado = 'Rechazado', coordinador_id = {coordinador}, version = version + 1
            WHERE id = {id}
            """, ct);
        RegistrarEventoDeCompromiso(compromiso, "CompromisoRechazado", coordinador, "Coordinador", ahora, motivo: motivo);
        await unidad.PersistirEnTransaccionAsync(ct);
        await tx.CommitAsync(ct);
        return HttpStatusCode.NoContent;
    }

    public async Task<IReadOnlyList<CompromisoPorRevisar>> ListarCompromisosPorRevisarAsync(Guid coordinador, CancellationToken ct)
    {
        var filas = await ConsultarCompromisosAsync(null, null, true, ct);
        var resultados = new List<CompromisoPorRevisar>();
        foreach (var fila in filas)
        {
            if (await AutorizarRevisionAsync(fila.ProgramaId, fila.PostulanteId, coordinador, ct) != HttpStatusCode.NoContent)
                continue;
            var datos = await DatosCompromisoAsync(fila, ct);
            resultados.Add(new(fila.Id, fila.BecaId, fila.BecarioId, datos.Identificacion, fila.ProgramaId,
                datos.Programa, fila.Numero!.Value, fila.Archivo!, fila.CargadaEn!.Value));
        }
        return resultados;
    }

    public async Task<(byte[] Contenido, string Mime, string Nombre)?> DescargarParaRevisionAsync(Guid id,
        int numero, Guid coordinador, CancellationToken ct)
    {
        var fila = (await ConsultarCompromisosAsync(id, null, true, ct)).SingleOrDefault();
        if (fila?.Numero != numero || fila.Archivo is null || fila.Tipo is null ||
            await AutorizarRevisionAsync(fila.ProgramaId, fila.PostulanteId, coordinador, ct) != HttpStatusCode.NoContent)
            return null;
        using var respuesta = await EnviarRutaAsync(HttpMethod.Post, "/internos/otorgamiento/compromisos/archivo",
            new { ruta = fila.Archivo }, ct);
        if (respuesta.StatusCode == HttpStatusCode.NotFound) return null;
        respuesta.EnsureSuccessStatusCode();
        var extension = fila.Tipo switch { "image/png" => "png", "image/jpeg" => "jpg", _ => "pdf" };
        return (await respuesta.Content.ReadAsByteArrayAsync(ct), fila.Tipo, $"compromiso-v{numero}.{extension}");
    }

    public async Task<byte[]?> DocumentoDeCompromisoAsync(Guid becaId, Guid titular, CancellationToken ct)
    {
        var fila = (await ConsultarCompromisosAsync(null, becaId, false, ct)).SingleOrDefault();
        if (fila is null || fila.PostulanteId != titular) return null;
        var datos = await DatosCompromisoAsync(fila, ct);
        using var respuesta = await EnviarRutaAsync(HttpMethod.Post, "/internos/otorgamiento/compromisos/documento",
            new
            {
                fila.TextoDeObligaciones,
                datos.Identificacion,
                datos.Programa,
                fila.MontoPorPeriodo,
                fila.DuracionEnPeriodos,
                fila.FechaLimiteDeEntrega
            }, ct);
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadAsByteArrayAsync(ct);
    }

    private Task<List<CompromisoConsultado>> ConsultarCompromisosAsync(Guid? id, Guid? becaId, bool enRevision, CancellationToken ct) =>
        db.Database.SqlQuery<CompromisoConsultado>($"""
            SELECT c.id, c.beca_id, c.becario_id, c.programa_id, o.postulante_id, o.postulacion_id,
                   c.texto_de_obligaciones, c.fecha_limite_de_entrega, o.monto_por_periodo, o.duracion_en_periodos,
                   v.numero, v.archivo_ruta AS archivo, v.archivo_tipo AS tipo, v.cargada_en
            FROM compromisos_del_becario c JOIN ofertas_de_beca o ON o.id = c.oferta_id
            LEFT JOIN LATERAL (
                SELECT numero, archivo_ruta, archivo_tipo, cargada_en FROM versiones_del_compromiso
                WHERE compromiso_id = c.id ORDER BY numero DESC LIMIT 1
            ) v ON true
            WHERE ({id.HasValue} = false OR c.id = {id}) AND ({becaId.HasValue} = false OR c.beca_id = {becaId})
              AND ({enRevision} = false OR (c.estado = 'EnRevision' AND v.numero IS NOT NULL))
            ORDER BY v.cargada_en, c.id
            """).ToListAsync(ct);

    private async Task<HttpStatusCode> AutorizarRevisionAsync(Guid programaId, Guid postulanteId, Guid coordinador, CancellationToken ct)
    {
        using var respuesta = await EnviarRutaAsync(HttpMethod.Post,
            $"/internos/otorgamiento/programas/{programaId}/validar-revision", new { actorId = coordinador, postulanteId }, ct);
        if (respuesta.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.NotFound))
            respuesta.EnsureSuccessStatusCode();
        return respuesta.StatusCode;
    }

    async Task<string?> Application.Seguimiento.IIdentificacionAcademica.Obtener(Guid oferta, Guid programa, CancellationToken ct)
    {
        var titular = await db.Database.SqlQuery<TitularAcademico>($"""
            SELECT postulante_id AS "PostulanteId", postulacion_id AS "PostulacionId"
            FROM ofertas_de_beca WHERE id={oferta} AND programa_id={programa}
            """).SingleOrDefaultAsync(ct);
        if (titular == null) return null;
        using var respuesta = await EnviarRutaAsync(HttpMethod.Post, $"/internos/otorgamiento/programas/{programa}/datos-compromiso", titular, ct);
        return respuesta.IsSuccessStatusCode ? (await respuesta.Content.ReadFromJsonAsync<DatosDeCompromiso>(ct))?.Identificacion : null;
    }
    private record TitularAcademico(Guid PostulanteId, Guid PostulacionId);

    private async Task<DatosDeCompromiso> DatosCompromisoAsync(CompromisoConsultado fila, CancellationToken ct)
    {
        using var respuesta = await EnviarRutaAsync(HttpMethod.Post,
            $"/internos/otorgamiento/programas/{fila.ProgramaId}/datos-compromiso", new { fila.PostulacionId, fila.PostulanteId }, ct);
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<DatosDeCompromiso>(ct)
            ?? throw new HttpRequestException("Programas no devolvió los datos del compromiso.");
    }

    private sealed record DatosDeCompromiso(string Programa, string Identificacion);
    private sealed record CompromisoConsultado(Guid Id, Guid BecaId, Guid BecarioId, Guid ProgramaId, Guid PostulanteId,
        Guid PostulacionId, string TextoDeObligaciones, DateTimeOffset FechaLimiteDeEntrega, decimal MontoPorPeriodo,
        int DuracionEnPeriodos, int? Numero, string? Archivo, string? Tipo, DateTimeOffset? CargadaEn);

    public sealed record CompromisoPorRevisar(Guid CompromisoId, Guid BecaId, Guid BecarioId, string Identificacion,
        Guid ProgramaId, string Programa, int NumeroDeVersion, string Archivo, DateTimeOffset CargadaEn);
}
