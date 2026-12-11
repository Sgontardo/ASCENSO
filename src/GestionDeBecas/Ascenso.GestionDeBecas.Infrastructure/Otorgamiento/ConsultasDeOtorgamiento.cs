using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;

public sealed record OfertaDelTitular(Guid OfertaId, Guid ProgramaId, string Estado, string TipoDeCobertura,
    decimal MontoPorPeriodo, int DuracionEnPeriodos, string[] Condiciones, bool ExigeCompromiso,
    DateTimeOffset FechaLimiteDeRespuesta, string Carta, DateTimeOffset? RespondidaEn, Guid? BecaId);

public sealed record CompromisoDelTitular(Guid CompromisoId, Guid BecaId, string Estado, DateTimeOffset FechaLimiteDeEntrega,
    string? MotivoDelUltimoRechazo, bool HabilitaDesembolsos, JsonElement Versiones);

public sealed record HabilitacionDeDesembolsos(Guid BecaId, bool HabilitaDesembolsos, string? EstadoDelCompromiso);

public sealed class ConsultasDeOtorgamiento(GestionDeBecasDbContext db)
{
    public Task<CompromisoDelTitular?> CompromisoAsync(Guid becaId, Guid titular, CancellationToken ct) =>
        db.Database.SqlQuery<CompromisoDelTitular>($"""
            SELECT c.id AS compromiso_id, c.beca_id, c.estado, c.fecha_limite_de_entrega,
                (SELECT v.motivo_de_rechazo FROM versiones_del_compromiso v
                 WHERE v.compromiso_id = c.id AND v.resultado = 'Rechazada'
                 ORDER BY v.numero DESC LIMIT 1) AS motivo_del_ultimo_rechazo,
                c.estado = 'Aprobado' AS habilita_desembolsos,
                COALESCE((SELECT jsonb_agg(jsonb_build_object('numero', v.numero, 'cargadaEn', v.cargada_en,
                    'resultado', v.resultado, 'motivoDeRechazo', v.motivo_de_rechazo) ORDER BY v.numero)
                    FROM versiones_del_compromiso v WHERE v.compromiso_id = c.id), '[]'::jsonb) AS versiones
            FROM compromisos_del_becario c JOIN ofertas_de_beca o ON o.id = c.oferta_id
            WHERE c.beca_id = {becaId} AND o.postulante_id = {titular}
            """).SingleOrDefaultAsync(ct);

    public Task<HabilitacionDeDesembolsos?> HabilitacionAsync(Guid becaId, CancellationToken ct) =>
        db.Database.SqlQuery<HabilitacionDeDesembolsos>($"""
            SELECT o.beca_id, (NOT o.exige_compromiso OR COALESCE(c.estado = 'Aprobado', false)) AS habilita_desembolsos,
                c.estado AS estado_del_compromiso
            FROM ofertas_de_beca o LEFT JOIN compromisos_del_becario c ON c.oferta_id = o.id
            WHERE o.beca_id = {becaId} AND o.estado = 'Aceptada'
            """).SingleOrDefaultAsync(ct);

    public Task<OfertaDelTitular?> OfertaAsync(Guid ofertaId, Guid titular, CancellationToken ct) =>
        db.Database.SqlQuery<OfertaDelTitular>($"""
            SELECT id AS oferta_id, programa_id, estado, tipo_de_cobertura, monto_por_periodo,
                duracion_en_periodos, condiciones, exige_compromiso, fecha_limite_de_respuesta,
                carta_ruta AS carta, respondida_en, beca_id
            FROM ofertas_de_beca
            WHERE id = {ofertaId} AND postulante_id = {titular}
            """).SingleOrDefaultAsync(ct);
}
