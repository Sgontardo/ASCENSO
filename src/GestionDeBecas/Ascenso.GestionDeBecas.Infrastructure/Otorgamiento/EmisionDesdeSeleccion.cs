using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;

public sealed record EmisionDesdeSeleccion(Guid PostulacionId, bool Emitida, Guid? OfertaId, decimal? MontoPorPeriodo,
    DateTimeOffset? FechaLimiteDeRespuesta, string? Motivo, decimal? Disponible = null);

public sealed partial class EmisionDeEnsayo
{
    public async Task<EmisionDesdeSeleccion> EmitirSeleccionadaAsync(Guid programaId, Guid postulacionId, Guid actorId,
        string rol, CancellationToken ct)
    {
        EmisionDesdeSeleccion Fallo(string motivo) => new(postulacionId, false, null, null, null, motivo);
        using var respuesta = await EnviarRutaAsync(HttpMethod.Post,
            $"/internos/otorgamiento/programas/{programaId}/postulaciones/{postulacionId}/preparacion",
            new { actorId, rol }, ct);
        if (respuesta.StatusCode == HttpStatusCode.Forbidden) return Fallo("AccesoDenegado");
        if (respuesta.StatusCode == HttpStatusCode.NotFound) return Fallo("PostulacionNoSeleccionada");
        if (respuesta.StatusCode == HttpStatusCode.Conflict) return Fallo("PostulacionNoDisponible");
        if (respuesta.StatusCode == HttpStatusCode.UnprocessableEntity)
            return Fallo((await respuesta.Content.ReadFromJsonAsync<MotivoDeEmision>(ct))?.Motivo ?? "EmisionNoPermitida");
        respuesta.EnsureSuccessStatusCode();

        var seleccion = await respuesta.Content.ReadFromJsonAsync<PreparacionDeEmision>(ct)
            ?? throw new HttpRequestException("Programas no devolvió la preparación de la oferta.");
        var vigente = await db.Database.SqlQuery<bool>($"""
            SELECT EXISTS (
                SELECT 1 FROM ofertas_de_beca WHERE postulacion_id = {postulacionId} AND estado IN ('Emitida','Aceptada')
            ) AS "Value"
            """).SingleAsync(ct);
        if (vigente) return Fallo("YaExisteParaLaPostulacion");

        var doble = await db.Database.SqlQuery<bool>($"""
            SELECT EXISTS (
                SELECT 1 FROM becas b JOIN ofertas_de_beca o ON o.id = b.oferta_id
                WHERE b.persona_id = {seleccion.PostulanteId} AND b.estado IN ('Otorgada','Activa','Suspendida','Renovada')
                    AND ((NOT {seleccion.PermiteAcumulacion} AND b.periodo_academico_id = {seleccion.PeriodoAcademicoId})
                        OR ({seleccion.TipoDeCobertura} = 'Total' AND o.tipo_de_cobertura = 'Total'))
            ) AS "Value"
            """).SingleAsync(ct);
        if (doble) return Fallo("NoDobleBeneficio");

        Guid? anterior = null;
        if (seleccion.Origen == "ListaDeEspera")
        {
            anterior = await db.Database.SqlQuery<Guid?>($"""
                SELECT o.id AS "Value" FROM ofertas_de_beca o
                LEFT JOIN reemplazos_de_ofertas_ensayo r ON r.oferta_expirada_id = o.id
                WHERE o.programa_id = {programaId} AND o.ciclo_id = {seleccion.CicloId}
                    AND o.estado = 'Expirada' AND r.oferta_id IS NULL
                    AND o.postulacion_id <> {postulacionId} AND o.postulante_id <> {seleccion.PostulanteId}
                ORDER BY o.respondida_en, o.id LIMIT 1
                """).SingleOrDefaultAsync(ct);
        }

        var ofertaId = Guid.NewGuid();
        var caracas = reloj.Ahora.ToOffset(TimeSpan.FromHours(-4)).AddDays(seleccion.DiasParaResponder);
        var limite = new DateTimeOffset(caracas.Year, caracas.Month, caracas.Day, 23, 59, 59, caracas.Offset).ToUniversalTime();
        var datos = new DatosDePublicacion(seleccion.CicloId, seleccion.PostulanteId, seleccion.UniversidadId,
            seleccion.CarreraId, seleccion.DuracionEnPeriodos, seleccion.ExigeCompromiso, limite, seleccion.Origen,
            actorId, seleccion.Carta, OfertaExpiradaId: anterior, TipoDeCobertura: seleccion.TipoDeCobertura,
            CostoDeReferencia: seleccion.CostoDeReferencia, RolEmisor: rol);
        var resultado = await EjecutarAsync(ofertaId, new SolicitudDeEmision(programaId, postulacionId,
            seleccion.PeriodoAcademicoId, seleccion.Monto, ReferenciaDeGestion(programaId, ofertaId), datos), ct);
        return resultado?.Estado == "Emitida"
            ? new EmisionDesdeSeleccion(postulacionId, true, ofertaId, seleccion.Monto, limite, null)
            : Fallo(resultado?.Estado == "SinReserva" ? "SinReserva" : "YaExisteParaLaPostulacion");
    }

    private sealed record MotivoDeEmision(string Motivo);

    private sealed record PreparacionDeEmision(Guid CicloId, Guid PostulanteId, Guid UniversidadId, Guid CarreraId,
        Guid PeriodoAcademicoId, string Origen, string TipoDeCobertura, decimal Monto, decimal? CostoDeReferencia,
        bool PermiteAcumulacion, int DiasParaResponder, int DuracionEnPeriodos, bool ExigeCompromiso, DatosDeCartaDeEnsayo Carta);
}
