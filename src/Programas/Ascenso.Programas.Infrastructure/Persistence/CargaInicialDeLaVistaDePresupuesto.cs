namespace Ascenso.Programas.Infrastructure.Persistence;

/// <summary>
/// HU-32 (design decisión 2): llena la vista de presupuesto con los programas que todavía no tienen fila, con las mismas
/// fórmulas del agregado. La usa la migración <c>Hu32VistaDePresupuesto</c>; es idempotente.
/// </summary>
public static class CargaInicialDeLaVistaDePresupuesto
{
    private const string Seleccion = """
                INSERT INTO programas.vista_presupuesto_de_programas
                    (programa_id, nombre, coordinador_id, estado, presupuesto_total, ofertas_emitidas, becas_sin_desembolsar,
                     renovaciones_pendientes, comprometido, desembolsado, disponible, cupo, cupo_disponible, calculado_en)
                SELECT p.id, p.nombre, p.coordinador_id,
                       CASE p.estado WHEN 1 THEN 'EnConfiguracion' WHEN 2 THEN 'PendienteDeAprobacion' ELSE 'Vigente' END,
                       t.total, r.ofertas, r.becas, r.renovaciones, r.ofertas + r.becas + r.renovaciones, r.desembolsado,
                       t.total - (r.ofertas + r.becas + r.renovaciones) - r.desembolsado,
                       p.cupo, p.cupo - r.ocupado, now()
                FROM programas.programas_de_beca p
                CROSS JOIN LATERAL (
                    SELECT COALESCE((SELECT SUM(a.monto) FROM programas.aportes a WHERE a.programa_id = p.id), 0)
                         + COALESCE((SELECT SUM(j.monto) FROM programas.ajustes_de_aporte j WHERE j.programa_id = p.id), 0) AS total) t
                CROSS JOIN LATERAL (
                    SELECT COALESCE(SUM(CASE WHEN x.estado = 'Vigente' AND x.origen = 'Oferta' THEN x.monto_reservado - x.monto_desembolsado END), 0) AS ofertas,
                           COALESCE(SUM(CASE WHEN x.estado = 'Vigente' AND x.origen = 'Beca' THEN x.monto_reservado - x.monto_desembolsado END), 0) AS becas,
                           COALESCE(SUM(CASE WHEN x.estado = 'Vigente' AND x.origen = 'Renovacion' THEN x.monto_reservado - x.monto_desembolsado END), 0) AS renovaciones,
                           COALESCE(SUM(x.monto_desembolsado), 0) AS desembolsado,
                           COUNT(*) FILTER (WHERE x.estado = 'Vigente' AND x.ocupa_cupo) AS ocupado
                    FROM programas.reservas_de_presupuesto x WHERE x.programa_id = p.id) r
                """;

    public const string Sql = Seleccion + "\nON CONFLICT (programa_id) DO NOTHING;";

    public const string ActualizarSql = Seleccion + """

                ON CONFLICT (programa_id) DO UPDATE
                SET nombre = EXCLUDED.nombre,
                    coordinador_id = EXCLUDED.coordinador_id,
                    estado = EXCLUDED.estado,
                    presupuesto_total = EXCLUDED.presupuesto_total,
                    ofertas_emitidas = EXCLUDED.ofertas_emitidas,
                    becas_sin_desembolsar = EXCLUDED.becas_sin_desembolsar,
                    renovaciones_pendientes = EXCLUDED.renovaciones_pendientes,
                    comprometido = EXCLUDED.comprometido,
                    desembolsado = EXCLUDED.desembolsado,
                    disponible = EXCLUDED.disponible,
                    cupo = EXCLUDED.cupo,
                    cupo_disponible = EXCLUDED.cupo_disponible,
                    calculado_en = EXCLUDED.calculado_en;
                """;
}
