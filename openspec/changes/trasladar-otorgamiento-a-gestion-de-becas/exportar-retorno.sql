-- Ejecutar en Gestión con los dos escritores en pausa. Solo para el ciclo aislado del ensayo.
\set ON_ERROR_STOP on
BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY;
WITH ofertas AS (SELECT * FROM public.ofertas_de_beca WHERE ciclo_id = :'ciclo'::uuid),
compromisos AS (SELECT * FROM public.compromisos_del_becario WHERE oferta_id IN (SELECT id FROM ofertas))
SELECT replace(encode(convert_to(jsonb_build_object(
    'ofertas', (SELECT jsonb_agg(o ORDER BY id) FROM ofertas o),
    'compromisos', (SELECT jsonb_agg(c ORDER BY id) FROM compromisos c),
    'versiones', (SELECT jsonb_agg(v ORDER BY id) FROM public.versiones_del_compromiso v
        WHERE compromiso_id IN (SELECT id FROM compromisos)),
    'becarios', (SELECT jsonb_agg(jsonb_build_object(
        'id', b.becario_id, 'postulante_id', b.persona_id, 'usuario_id', m.contenido::jsonb->>'usuarioId',
        'oferta_de_origen_id', b.oferta_id, 'habilitado_en', o.respondida_en) ORDER BY b.becario_id)
        FROM public.becas b JOIN ofertas o ON b.id = o.beca_id AND b.oferta_id = o.id AND o.postulante_id = b.persona_id
        JOIN public.outbox_mensajes m ON m.tipo = 'OfertaAceptada' AND m.contenido::jsonb->>'ofertaId' = o.id::text
        WHERE b.estado = 'Activa' AND m.procesado_en IS NOT NULL),
    'pendientes', (SELECT count(*) FROM public.outbox_mensajes WHERE procesado_en IS NULL)
)::text, 'UTF8'), 'base64'), chr(10), '');
COMMIT;
