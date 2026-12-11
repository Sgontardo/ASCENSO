using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;

public sealed partial class EmisionDeEnsayo
{
    public async Task<ResultadoDeAceptacion?> AceptarAsync(Guid ofertaId, Guid titular, CancellationToken ct)
    {
        var aceptada = await RegistrarRespuestaAsync(ofertaId, titular, "Aceptada", null, null, ct, esPublica: true);
        if (aceptada?.BecaId is not Guid becaId) return null;
        var respuesta = (await ObtenerRespuestaAsync(ofertaId, ct))!;
        var datos = JsonSerializer.Deserialize<DatosDeAceptacion>(respuesta.DatosAceptacion!, Json)!;
        return new ResultadoDeAceptacion(ofertaId, becaId, datos.BecarioId, datos.FechaLimiteDeEntrega.HasValue,
            datos.FechaLimiteDeEntrega);
    }

    private async Task<DatosDeAceptacion?> PrepararAceptacionAsync(Guid ofertaId, OfertaParaRespuesta oferta,
        DateTimeOffset ahora, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT pg_advisory_xact_lock(hashtextextended({oferta.PostulanteId.ToString()}, 0))
            """, ct);
        if (oferta.TipoDeCobertura == "Total")
        {
            var doble = await db.Database.SqlQuery<bool>($"""
                SELECT EXISTS (
                    SELECT 1 FROM ofertas_de_beca o LEFT JOIN becas b ON b.oferta_id = o.id
                    LEFT JOIN respuestas_de_ofertas_ensayo r ON r.oferta_id = o.id
                    WHERE o.id <> {ofertaId} AND o.postulante_id = {oferta.PostulanteId}
                        AND o.tipo_de_cobertura = 'Total' AND (b.estado IN ('Otorgada','Activa','Suspendida','Renovada')
                            OR (o.estado = 'Emitida' AND r.estado_objetivo = 'Aceptada'))
                ) AS "Value"
                """).SingleAsync(ct);
            if (doble) return null;
        }

        using var remoto = await EnviarRutaAsync(HttpMethod.Post,
            $"/internos/otorgamiento/programas/{oferta.ProgramaId}/preparacion-aceptacion",
            new { ofertaId, oferta.PostulanteId, oferta.PeriodoAcademicoId, coberturaTotal = oferta.TipoDeCobertura == "Total" }, ct);
        if (remoto.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.UnprocessableEntity) return null;
        remoto.EnsureSuccessStatusCode();
        var requisitos = await remoto.Content.ReadFromJsonAsync<PreparacionDeAceptacion>(ct)
            ?? throw new HttpRequestException("Programas no devolvió los datos de aceptación.");
        var periodo = await calendario.ObtenerPorIdAsync(oferta.PeriodoAcademicoId, ct);
        if (periodo.EsFallo) throw new HttpRequestException("Calendario no devolvió el periodo de la oferta.");
        var existente = await db.Becas.AsNoTracking().Where(b => b.PersonaId == oferta.PostulanteId)
            .OrderBy(b => b.Id).Select(b => (Guid?)b.BecarioId).FirstOrDefaultAsync(ct);
        var becarioId = requisitos.BecarioId ?? existente ??
            new Guid(SHA256.HashData(oferta.PostulanteId.ToByteArray())[..16]);
        DateTimeOffset? fecha = null;
        if (oferta.ExigeCompromiso)
        {
            if (requisitos.CoordinadorId == Guid.Empty || requisitos.DiasParaEntregar is null or <= 0
                || string.IsNullOrWhiteSpace(requisitos.Obligaciones))
                return null;
            var dia = ahora.ToOffset(TimeSpan.FromHours(-4)).AddDays(requisitos.DiasParaEntregar.Value);
            fecha = new DateTimeOffset(dia.Year, dia.Month, dia.Day, 23, 59, 59, dia.Offset).ToUniversalTime();
        }

        return new DatosDeAceptacion(becarioId, periodo.Valor.Codigo, requisitos.CoordinadorId, requisitos.Obligaciones, fecha);
    }

    private async Task CrearBecaYCompromisoAsync(Guid ofertaId, OfertaParaRespuesta oferta,
        RespuestaDeEnsayo respuesta, DatosDeAceptacion datos, CancellationToken ct)
    {
        var id = respuesta.BecaId!.Value;
        var beca = Beca.Otorgar(new DatosDeOtorgamiento(new BecaId(id), new OfertaId(ofertaId),
            new BecarioId(datos.BecarioId), new PersonaId(oferta.PostulanteId), new ProgramaId(oferta.ProgramaId),
            new UniversidadId(oferta.UniversidadId), PeriodoAcademico.Crear(datos.Periodo).Valor,
            oferta.PeriodoAcademicoId, Dinero.Crear(oferta.MontoPorPeriodo, opciones.MonedaPorDefecto).Valor,
            oferta.DuracionEnPeriodos, oferta.ExigeCompromiso),
            ContextoDeDecision.Crear(respuesta.ActorId, "Postulante", respuesta.DecididaEn, "Aceptar la oferta").Valor);
        if (beca.EsFallo) throw new InvalidOperationException(beca.Error.Mensaje);
        await becas.GuardarAsync(beca.Valor, ct);

        if (datos.FechaLimiteDeEntrega is DateTimeOffset limite)
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO compromisos_del_becario (id, beca_id, becario_id, oferta_id, programa_id, coordinador_id,
                    texto_de_obligaciones, fecha_limite_de_entrega, estado, requerido_en, version, alerta_de_vencimiento_emitida)
                VALUES ({Guid.NewGuid()}, {id}, {datos.BecarioId}, {ofertaId}, {oferta.ProgramaId}, {datos.CoordinadorId},
                    {datos.Obligaciones}, {limite}, 'Pendiente', {respuesta.DecididaEn}, 1, false)
                """, ct);
    }

    private sealed record PreparacionDeAceptacion(Guid? BecarioId, Guid CoordinadorId, string? Obligaciones, int? DiasParaEntregar);

    private sealed record DatosDeAceptacion(Guid BecarioId, string Periodo, Guid CoordinadorId, string? Obligaciones,
        DateTimeOffset? FechaLimiteDeEntrega);
}
