using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;

public sealed record ResultadoDeRespuestaDeEnsayo(Guid OfertaId, string Estado, Guid? BecaId, decimal? MontoLiberado);

public sealed partial class EmisionDeEnsayo
{
    internal const string OrigenRespuestasDeEnsayo = "Ascenso.GestionDeBecas.Ensayo";

    public async Task<ResultadoDeRespuestaDeEnsayo?> ResponderAsync(Guid ofertaId, Guid actorId,
        Guid? becarioId, CancellationToken ct)
    {
        var objetivo = becarioId.HasValue ? "Aceptada" : "Expirada";
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var oferta = await BloquearOfertaAsync(ofertaId, ct);
            if (oferta is null) return null;
            var existente = await ObtenerRespuestaAsync(ofertaId, ct);
            if (existente is not null)
            {
                if (existente.EstadoObjetivo != objetivo || existente.BecarioId != becarioId)
                    return null;
            }
            else
            {
                var ahora = reloj.Ahora;
                var vencida = ahora > oferta.FechaLimiteDeRespuesta;
                if (oferta.Estado != "Emitida" || vencida == becarioId.HasValue)
                    return null;

                Guid? becaId = becarioId.HasValue ? Guid.NewGuid() : null;
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO respuestas_de_ofertas_ensayo
                        (oferta_id, operacion_id, estado_objetivo, beca_id, becario_id, actor_id, decidida_en)
                    VALUES ({ofertaId}, {Guid.NewGuid()}, {objetivo}, {becaId}, {becarioId}, {actorId}, {ahora})
                    """, ct);
            }
            await tx.CommitAsync(ct);
        }

        return await ConfirmarRespuestaAsync(ofertaId, ct);
    }

    private async Task<ResultadoDeRespuestaDeEnsayo?> ConfirmarRespuestaAsync(Guid ofertaId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var oferta = await BloquearOfertaAsync(ofertaId, ct);
        var respuesta = await ObtenerRespuestaAsync(ofertaId, ct);
        if (oferta is null || respuesta is null) return null;

        if (oferta.Estado == respuesta.EstadoObjetivo)
            return new(ofertaId, oferta.Estado, respuesta.BecaId, respuesta.MontoLiberado);
        if (oferta.Estado != "Emitida") return null;

        var tipo = respuesta.BecaId.HasValue ? "OfertaAceptada" : "OfertaExpirada";
        decimal? liberado = null;
        if (respuesta.BecaId is Guid becaId)
        {
            using var remoto = await EnviarRutaAsync(HttpMethod.Put,
                $"/api/programas/{oferta.ProgramaId}/reservas/{oferta.ReservaId}/vinculo-beca",
                new { ofertaId, becaId }, ct);
            remoto.EnsureSuccessStatusCode();
        }
        else
        {
            using var remoto = await EnviarAsync(oferta.ProgramaId, $"/{ofertaId}/liberacion",
                new { respuesta.OperacionId, repetirMontoConfirmado = true }, ct);
            remoto.EnsureSuccessStatusCode();
            liberado = (await remoto.Content.ReadFromJsonAsync<LiberacionDeOferta>(ct))?.MontoLiberado
                ?? throw new HttpRequestException("Programas no devolvió el monto liberado.");
        }

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE ofertas_de_beca SET estado = {respuesta.EstadoObjetivo}, beca_id = {respuesta.BecaId},
                respondida_en = {respuesta.DecididaEn}, version = version + 1 WHERE id = {ofertaId};
            UPDATE respuestas_de_ofertas_ensayo SET monto_liberado = {liberado} WHERE oferta_id = {ofertaId};
            """, ct);
        var contenido = respuesta.BecaId.HasValue
            ? JsonSerializer.Serialize(new
            {
                ofertaId, oferta.ProgramaId, oferta.CicloId, oferta.PostulacionId, oferta.PostulanteId,
                respuesta.BecaId, respuesta.BecarioId, oferta.UniversidadId, oferta.PeriodoAcademicoId,
                oferta.MontoPorPeriodo, oferta.DuracionEnPeriodos, oferta.Condiciones, oferta.ExigeCompromiso
            }, Json)
            : JsonSerializer.Serialize(new
            {
                ofertaId, oferta.ProgramaId, oferta.CicloId, oferta.PostulacionId, oferta.PostulanteId,
                oferta.FechaLimiteDeRespuesta, montoLiberado = liberado
            }, Json);
        db.Bitacora.Add(new BitacoraFila
        {
            Id = Guid.NewGuid(), EventoId = respuesta.OperacionId, AgregadoId = ofertaId,
            TipoDeEvento = tipo, ActorId = respuesta.ActorId, ActorRol = "Integracion",
            Justificacion = "Respuesta de oferta en el ensayo de Otorgamiento.",
            OcurridoEn = respuesta.DecididaEn, RegistradoEn = reloj.Ahora, Datos = contenido
        });
        db.OutboxMensajes.Add(new OutboxMensajeFila
        {
            Id = respuesta.OperacionId, Tipo = tipo, Origen = OrigenRespuestasDeEnsayo,
            Correlacion = oferta.CicloId.ToString(), OcurridoEn = respuesta.DecididaEn,
            CreadoEn = reloj.Ahora, Contenido = contenido
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(ofertaId, respuesta.EstadoObjetivo, respuesta.BecaId, liberado);
    }

    private Task<bool> ValidarReemplazoAsync(Guid ofertaId, SolicitudDeEmision solicitud,
        DatosDePublicacion datos, Guid anterior, CancellationToken ct)
    {
        if (anterior == Guid.Empty || anterior == ofertaId || datos.Origen != "ListaDeEspera")
            return Task.FromResult(false);

        return db.Database.SqlQuery<bool>($"""
            SELECT EXISTS (
                SELECT 1 FROM ofertas_de_beca WHERE id = {anterior} AND estado = 'Expirada'
                    AND programa_id = {solicitud.ProgramaId} AND ciclo_id = {datos.CicloId}
                    AND postulacion_id <> {solicitud.PostulacionId} AND postulante_id <> {datos.PostulanteId}
            ) AS "Value"
            """).SingleAsync(ct);
    }

    private async Task<OfertaParaRespuesta?> BloquearOfertaAsync(Guid ofertaId, CancellationToken ct)
    {
        var filas = await db.Database.SqlQuery<OfertaParaRespuesta>($"""
            SELECT programa_id, ciclo_id, postulacion_id, postulante_id, universidad_id, periodo_academico_id,
                fecha_limite_de_respuesta, reserva_id, estado, monto_por_periodo, duracion_en_periodos,
                condiciones, exige_compromiso
            FROM ofertas_de_beca WHERE id = {ofertaId} FOR UPDATE
            """).ToListAsync(ct);
        return filas.SingleOrDefault();
    }

    private Task<RespuestaDeEnsayo?> ObtenerRespuestaAsync(Guid ofertaId, CancellationToken ct)
        => db.Database.SqlQuery<RespuestaDeEnsayo>($"""
            SELECT operacion_id, estado_objetivo, beca_id, becario_id, actor_id, decidida_en, monto_liberado
            FROM respuestas_de_ofertas_ensayo WHERE oferta_id = {ofertaId}
            """).SingleOrDefaultAsync(ct);

    private sealed record OfertaParaRespuesta(Guid ProgramaId, Guid CicloId, Guid PostulacionId, Guid PostulanteId,
        Guid UniversidadId, Guid PeriodoAcademicoId, DateTimeOffset FechaLimiteDeRespuesta, Guid ReservaId, string Estado,
        decimal MontoPorPeriodo, int DuracionEnPeriodos, string[] Condiciones, bool ExigeCompromiso);

    private sealed record RespuestaDeEnsayo(Guid OperacionId, string EstadoObjetivo, Guid? BecaId, Guid? BecarioId,
        Guid ActorId, DateTimeOffset DecididaEn, decimal? MontoLiberado);

    private sealed record LiberacionDeOferta(decimal MontoLiberado);
}
