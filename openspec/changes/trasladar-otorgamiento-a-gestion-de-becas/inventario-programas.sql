-- Ejecutar en la base de Programas restaurada para el ensayo. Solo lectura.
BEGIN TRANSACTION ISOLATION LEVEL REPEATABLE READ READ ONLY;

SELECT estado, COUNT(*) AS ofertas FROM programas.ofertas_de_beca GROUP BY estado ORDER BY estado;
SELECT estado, COUNT(*) AS compromisos FROM programas.compromisos_del_becario GROUP BY estado ORDER BY estado;

SELECT o.id AS oferta_id, o.beca_id, o.programa_id, o.estado, o.reserva_id,
       r.origen, r.origen_id, r.estado AS estado_reserva
FROM programas.ofertas_de_beca AS o
LEFT JOIN programas.reservas_de_presupuesto AS r ON r.id = o.reserva_id
WHERE r.id IS NULL
   OR r.programa_id IS DISTINCT FROM o.programa_id
   OR r.oferta_original_id IS DISTINCT FROM o.id
   OR (o.estado = 'Aceptada' AND (o.beca_id IS NULL OR r.origen <> 'Beca' OR r.origen_id IS DISTINCT FROM o.beca_id))
   OR (o.estado = 'Emitida' AND (r.origen <> 'Oferta' OR r.estado <> 'Vigente'))
   OR (o.estado IN ('Rechazada', 'Expirada') AND r.estado <> 'Liberada')
ORDER BY o.id;

SELECT c.id AS compromiso_id, c.oferta_id, c.beca_id, c.becario_id
FROM programas.compromisos_del_becario AS c
LEFT JOIN programas.ofertas_de_beca AS o ON o.id = c.oferta_id
WHERE o.id IS NULL OR o.beca_id IS DISTINCT FROM c.beca_id OR o.programa_id IS DISTINCT FROM c.programa_id
ORDER BY c.id;

SELECT programa_id, origen, estado, COUNT(*) AS reservas,
       SUM(monto_reservado) AS reservado, SUM(monto_desembolsado) AS desembolsado,
       COUNT(*) FILTER (WHERE estado = 'Vigente' AND ocupa_cupo) AS cupos_ocupados
FROM programas.reservas_de_presupuesto
GROUP BY programa_id, origen, estado
ORDER BY programa_id, origen, estado;

SELECT tipo, COUNT(*) AS sin_despachar
FROM programas.outbox
WHERE enviado_en IS NULL
  AND tipo IN ('OfertaEmitida', 'OfertaAceptada', 'OfertaRechazada', 'OfertaExpirada', 'CompromisoAprobado', 'CompromisoRechazado')
GROUP BY tipo
ORDER BY tipo;

SELECT id AS evento_id, tipo, correlacion, ocurrido_en, intentos, ultimo_error
FROM programas.outbox
WHERE enviado_en IS NULL
  AND tipo IN ('OfertaEmitida', 'OfertaAceptada', 'OfertaRechazada', 'OfertaExpirada', 'CompromisoAprobado', 'CompromisoRechazado')
ORDER BY ocurrido_en, id;

COMMIT;
