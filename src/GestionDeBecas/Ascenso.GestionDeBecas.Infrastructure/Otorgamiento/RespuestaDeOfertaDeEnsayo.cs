using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;

public sealed record ResultadoDeRespuestaDeEnsayo(Guid OfertaId, string Estado, Guid? BecaId, decimal? MontoLiberado);
public sealed record ResultadoDeAceptacion(Guid OfertaId, Guid BecaId, Guid BecarioId, bool CompromisoPendiente,
    DateTimeOffset? FechaLimiteDeEntrega);

public sealed partial class EmisionDeEnsayo
{
    internal const string OrigenRespuestasDeEnsayo = "Ascenso.GestionDeBecas.Ensayo";

    public async Task<ResultadoDeRespuestaDeEnsayo?> ResponderAsync(Guid ofertaId, Guid actorId,
        Guid? becarioId, CancellationToken ct)
        => await RegistrarRespuestaAsync(ofertaId, actorId, becarioId.HasValue ? "Aceptada" : "Expirada",
            becarioId, null, ct);

    public Task<ResultadoDeRespuestaDeEnsayo?> RechazarAsync(Guid ofertaId, Guid titular, string? motivo, CancellationToken ct)
        => RegistrarRespuestaAsync(ofertaId, titular, "Rechazada", null, motivo, ct);

    private async Task<ResultadoDeRespuestaDeEnsayo?> RegistrarRespuestaAsync(Guid ofertaId, Guid actorId,
        string objetivo, Guid? becarioId, string? motivo, CancellationToken ct, bool esPublica = false)
    {
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var oferta = await BloquearOfertaAsync(ofertaId, ct);
            if (oferta is null || ((objetivo == "Rechazada" || esPublica) && oferta.PostulanteId != actorId))
                return null;
            var existente = await ObtenerRespuestaAsync(ofertaId, ct);
            if (existente is not null)
            {
                if (existente.EstadoObjetivo != objetivo || (esPublica ? existente.DatosAceptacion is null : existente.BecarioId != becarioId)
                    || existente.MotivoDeRechazo != motivo)
                    return null;
            }
            else
            {
                var ahora = reloj.Ahora;
                var vencida = ahora > oferta.FechaLimiteDeRespuesta;
                if (oferta.Estado != "Emitida" || vencida != (objetivo == "Expirada"))
                    return null;

                DatosDeAceptacion? datos = null;
                if (esPublica)
                {
                    datos = await PrepararAceptacionAsync(ofertaId, oferta, ahora, ct);
                    if (datos is null) return null;
                    becarioId = datos.BecarioId;
                }
                var datosJson = datos is null ? null : JsonSerializer.Serialize(datos, Json);
                Guid? becaId = becarioId.HasValue ? Guid.NewGuid() : null;
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO respuestas_de_ofertas_ensayo
                        (oferta_id, operacion_id, estado_objetivo, beca_id, becario_id, actor_id, decidida_en,
                         motivo_de_rechazo, datos_aceptacion)
                    VALUES ({ofertaId}, {Guid.NewGuid()}, {objetivo}, {becaId}, {becarioId}, {actorId}, {ahora}, {motivo},
                        {datosJson})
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

        var tipo = respuesta.EstadoObjetivo switch
        {
            "Aceptada" => "OfertaAceptada",
            "Rechazada" => "OfertaRechazada",
            _ => "OfertaExpirada",
        };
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
                respondida_en = {respuesta.DecididaEn}, motivo_de_rechazo = {respuesta.MotivoDeRechazo},
                version = version + 1 WHERE id = {ofertaId};
            UPDATE respuestas_de_ofertas_ensayo SET monto_liberado = {liberado} WHERE oferta_id = {ofertaId};
            """, ct);
        var contenido = respuesta.BecaId.HasValue
            ? JsonSerializer.Serialize(new
            {
                ofertaId, oferta.ProgramaId, oferta.CicloId, oferta.PostulacionId, oferta.PostulanteId,
                respuesta.BecaId, respuesta.BecarioId, usuarioId = respuesta.DatosAceptacion is not null ? (Guid?)respuesta.ActorId : null,
                oferta.UniversidadId, oferta.PeriodoAcademicoId,
                oferta.MontoPorPeriodo, oferta.DuracionEnPeriodos, oferta.Condiciones, oferta.ExigeCompromiso
            }, Json)
            : JsonSerializer.Serialize(new
            {
                ofertaId, oferta.ProgramaId, oferta.CicloId, oferta.PostulacionId, oferta.PostulanteId,
                oferta.FechaLimiteDeRespuesta, montoLiberado = liberado, motivo = respuesta.MotivoDeRechazo
            }, Json);
        db.Bitacora.Add(new BitacoraFila
        {
            Id = Guid.NewGuid(), EventoId = respuesta.OperacionId, AgregadoId = ofertaId,
            TipoDeEvento = tipo, ActorId = respuesta.ActorId,
            ActorRol = (respuesta.EstadoObjetivo == "Rechazada" || respuesta.DatosAceptacion is not null) ? "Postulante" : "Integracion",
            Justificacion = respuesta.MotivoDeRechazo ?? "Respuesta de oferta de Otorgamiento.",
            OcurridoEn = respuesta.DecididaEn, RegistradoEn = reloj.Ahora, Datos = contenido
        });
        db.OutboxMensajes.Add(new OutboxMensajeFila
        {
            Id = respuesta.OperacionId, Tipo = tipo, Origen = OrigenRespuestasDeEnsayo,
            Correlacion = oferta.CicloId.ToString(), OcurridoEn = respuesta.DecididaEn,
            CreadoEn = reloj.Ahora, Contenido = contenido
        });
        if (respuesta.DatosAceptacion is { } json)
            await CrearBecaYCompromisoAsync(ofertaId, oferta, respuesta, JsonSerializer.Deserialize<DatosDeAceptacion>(json, Json)!, ct);
        await unidad.PersistirEnTransaccionAsync(ct);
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
                condiciones, exige_compromiso, tipo_de_cobertura
            FROM ofertas_de_beca WHERE id = {ofertaId} FOR UPDATE
            """).ToListAsync(ct);
        return filas.SingleOrDefault();
    }

    private Task<RespuestaDeEnsayo?> ObtenerRespuestaAsync(Guid ofertaId, CancellationToken ct)
        => db.Database.SqlQuery<RespuestaDeEnsayo>($"""
            SELECT operacion_id, estado_objetivo, beca_id, becario_id, actor_id, decidida_en, monto_liberado, motivo_de_rechazo,
                datos_aceptacion
            FROM respuestas_de_ofertas_ensayo WHERE oferta_id = {ofertaId}
            """).SingleOrDefaultAsync(ct);

    private sealed record OfertaParaRespuesta(Guid ProgramaId, Guid CicloId, Guid PostulacionId, Guid PostulanteId,
        Guid UniversidadId, Guid PeriodoAcademicoId, DateTimeOffset FechaLimiteDeRespuesta, Guid ReservaId, string Estado,
        decimal MontoPorPeriodo, int DuracionEnPeriodos, string[] Condiciones, bool ExigeCompromiso, string TipoDeCobertura);

    private sealed record RespuestaDeEnsayo(Guid OperacionId, string EstadoObjetivo, Guid? BecaId, Guid? BecarioId,
        Guid ActorId, DateTimeOffset DecididaEn, decimal? MontoLiberado, string? MotivoDeRechazo, string? DatosAceptacion);

    private sealed record LiberacionDeOferta(decimal MontoLiberado);
}
