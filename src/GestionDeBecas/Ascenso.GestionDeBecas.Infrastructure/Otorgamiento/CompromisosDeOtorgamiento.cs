using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;

public sealed partial class EmisionDeEnsayo
{
    public const int TamanoMaximoDeCompromiso = 10 * 1024 * 1024;

    public async Task<(HttpStatusCode Estado, int? Numero)> CargarCompromisoAsync(Guid becaId, Guid titular,
        byte[] contenido, string tipoMime, CancellationToken ct)
    {
        if (contenido.Length is 0 or > TamanoMaximoDeCompromiso
            || tipoMime is not ("application/pdf" or "image/jpeg" or "image/png"))
            return (HttpStatusCode.BadRequest, null);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var compromiso = await BloquearCompromisoAsync(becaId, porBeca: true, ct);
        if (compromiso is null || compromiso.PostulanteId != titular) return (HttpStatusCode.NotFound, null);
        var ahora = reloj.Ahora;
        if (compromiso.Estado is not ("Pendiente" or "Rechazado") || ahora > compromiso.FechaLimiteDeEntrega)
            return (HttpStatusCode.Conflict, null);
        var beca = await becas.ObtenerPorIdConBloqueoAsync(new BecaId(becaId), ct);
        if (beca?.Estado != EstadoBeca.Otorgada) return (HttpStatusCode.Conflict, null);

        var numero = await db.Database.SqlQuery<int>($"""
            SELECT CAST(COALESCE(MAX(numero), 0) + 1 AS integer) AS "Value"
            FROM versiones_del_compromiso WHERE compromiso_id = {compromiso.Id}
            """).SingleAsync(ct);
        var archivoId = Guid.NewGuid();
        using var remoto = await EnviarRutaAsync(HttpMethod.Put,
            $"/internos/otorgamiento/becas/{becaId}/compromisos/{archivoId}", new { contenido, tipoMime }, ct);
        remoto.EnsureSuccessStatusCode();
        var archivo = await remoto.Content.ReadFromJsonAsync<ArchivoDeCompromiso>(ct)
            ?? throw new HttpRequestException("El almacenamiento no devolvió la ruta del compromiso.");

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO versiones_del_compromiso (id, compromiso_id, numero, archivo_ruta, archivo_tipo, archivo_tamano, cargada_en)
            VALUES ({archivoId}, {compromiso.Id}, {numero}, {archivo.Ruta}, {tipoMime}, {(long)contenido.Length}, {ahora});
            UPDATE compromisos_del_becario SET estado = 'EnRevision', version = version + 1 WHERE id = {compromiso.Id};
            """, ct);
        RegistrarEventoDeCompromiso(compromiso, "CompromisoCargado", titular, "Becario", ahora, numero, archivo.Ruta);
        await unidad.PersistirEnTransaccionAsync(ct);
        await tx.CommitAsync(ct);
        return (HttpStatusCode.OK, numero);
    }

    public async Task<HttpStatusCode> AprobarCompromisoAsync(Guid id, Guid coordinador, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var compromiso = await BloquearCompromisoAsync(id, porBeca: false, ct);
        if (compromiso is null) return HttpStatusCode.NotFound;
        var autorizado = await AutorizarRevisionAsync(compromiso.ProgramaId, compromiso.PostulanteId, coordinador, ct);
        if (autorizado != HttpStatusCode.NoContent) return autorizado;
        if (compromiso.Estado == "Aprobado") return HttpStatusCode.NoContent;
        if (compromiso.Estado != "EnRevision") return HttpStatusCode.Conflict;
        var beca = await becas.ObtenerPorIdConBloqueoAsync(new BecaId(compromiso.BecaId), ct);
        if (beca?.Estado != EstadoBeca.Otorgada) return HttpStatusCode.Conflict;

        var ahora = reloj.Ahora;
        var revisadas = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE versiones_del_compromiso SET resultado = 'Aprobada', revisada_por = {coordinador}, revisada_en = {ahora}
            WHERE compromiso_id = {id} AND resultado IS NULL AND numero =
                (SELECT MAX(numero) FROM versiones_del_compromiso WHERE compromiso_id = {id})
            """, ct);
        if (revisadas != 1) return HttpStatusCode.Conflict;

        var activa = beca.Activar(ContextoDeDecision.Crear(coordinador, "Coordinador", ahora, "Aprobar el compromiso").Valor);
        if (activa.EsFallo) return HttpStatusCode.Conflict;
        await becas.GuardarAsync(beca, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE compromisos_del_becario SET estado = 'Aprobado', coordinador_id = {coordinador}, version = version + 1
            WHERE id = {id}
            """, ct);
        RegistrarEventoDeCompromiso(compromiso, "CompromisoAprobado", coordinador, "Coordinador", ahora);
        await unidad.PersistirEnTransaccionAsync(ct);
        await tx.CommitAsync(ct);
        return HttpStatusCode.NoContent;
    }

    private async Task<CompromisoParaEscritura?> BloquearCompromisoAsync(Guid id, bool porBeca, CancellationToken ct)
    {
        var filas = await db.Database.SqlQuery<CompromisoParaEscritura>($"""
            SELECT c.id, c.beca_id, c.becario_id, c.programa_id, c.coordinador_id, c.estado,
                c.fecha_limite_de_entrega, o.postulante_id
            FROM compromisos_del_becario c JOIN ofertas_de_beca o ON o.id = c.oferta_id
            WHERE CASE WHEN {porBeca} THEN c.beca_id ELSE c.id END = {id}
            FOR UPDATE OF c
            """).ToListAsync(ct);
        return filas.SingleOrDefault();
    }

    private void RegistrarEventoDeCompromiso(CompromisoParaEscritura c, string tipo, Guid actor, string rol,
        DateTimeOffset ahora, int? numero = null, string? archivo = null, string? motivo = null)
    {
        var eventoId = Guid.NewGuid();
        var datos = JsonSerializer.Serialize(new
        {
            compromisoId = c.Id, c.BecaId, c.BecarioId, c.ProgramaId,
            coordinadorId = rol == "Coordinador" ? actor : c.CoordinadorId,
            numeroDeVersion = numero, archivo, motivo, c.FechaLimiteDeEntrega, ocurridoEn = ahora
        }, Json);
        db.Bitacora.Add(new BitacoraFila
        {
            Id = Guid.NewGuid(), EventoId = eventoId, AgregadoId = c.Id, TipoDeEvento = tipo,
            ActorId = actor, ActorRol = rol, OcurridoEn = ahora, RegistradoEn = ahora,
            Datos = datos, Justificacion = motivo ?? "Gestión del compromiso del becario."
        });
        db.OutboxMensajes.Add(new OutboxMensajeFila
        {
            Id = eventoId, Tipo = tipo, Origen = "gestion-de-becas", Correlacion = c.BecaId.ToString(),
            OcurridoEn = ahora, CreadoEn = ahora, Contenido = datos
        });
    }

    private sealed record ArchivoDeCompromiso(string Ruta);

    private sealed record CompromisoParaEscritura(Guid Id, Guid BecaId, Guid BecarioId, Guid ProgramaId,
        Guid CoordinadorId, string Estado, DateTimeOffset FechaLimiteDeEntrega, Guid PostulanteId);
}
