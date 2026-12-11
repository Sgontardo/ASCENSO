-- Solo lectura. Ejecutar contra la base de Programas antes de incorporar datos históricos al flujo.
BEGIN TRANSACTION ISOLATION LEVEL REPEATABLE READ READ ONLY;

WITH movimientos AS (
    SELECT p.id AS programa_id, (m->>'operacionId')::uuid AS operacion_id,
           (m->>'reservaId')::uuid AS reserva_id, (m->>'monto')::numeric AS monto,
           (m->>'pagoOriginalId')::uuid AS pago_original_id
    FROM programas.programas_de_beca AS p
    CROSS JOIN LATERAL jsonb_array_elements(p.movimientos_de_desembolso) AS m
), asientos AS (
    SELECT p.operacion_id AS desembolso_id, p.programa_id, p.reserva_id, p.monto,
           COALESCE(SUM(d.monto), 0) AS monto_devuelto
    FROM movimientos AS p
    LEFT JOIN movimientos AS d ON d.programa_id = p.programa_id AND d.pago_original_id = p.operacion_id
    WHERE p.pago_original_id IS NULL
    GROUP BY p.operacion_id, p.programa_id, p.reserva_id, p.monto
)
SELECT COALESCE(h.desembolso_id, a.desembolso_id) AS desembolso_id,
       h.beca_id, a.programa_id, a.reserva_id, h.monto AS pago_historial,
       a.monto AS pago_asentado, h.monto_devuelto AS devuelto_historial,
       a.monto_devuelto AS devuelto_asentado
FROM programas.historial_desembolsos AS h
FULL JOIN asientos AS a USING (desembolso_id)
WHERE h.monto IS DISTINCT FROM a.monto OR h.monto_devuelto IS DISTINCT FROM a.monto_devuelto
ORDER BY desembolso_id;

COMMIT;
