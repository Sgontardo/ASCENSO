-- Ensayo aislado de vuelta a Programas. El lote es el JSON exportado de Gestión
-- en base64 y ambos escritores deben estar detenidos durante toda la comparación.
\set ON_ERROR_STOP on
BEGIN;
SET LOCAL search_path = pg_temp, programas;
LOCK TABLE programas.ofertas_de_beca, programas.becarios, programas.compromisos_del_becario,
    programas.versiones_del_compromiso, programas.reservas_de_presupuesto,
    programas.postulaciones_seleccionadas, programas.historial_becas IN SHARE ROW EXCLUSIVE MODE;
CREATE TEMP TABLE entrada AS
SELECT convert_from(decode(:'lote', 'base64'), 'UTF8')::jsonb AS datos, :'ciclo'::uuid AS ciclo;
CREATE TEMP TABLE ofertas AS
SELECT o.* FROM entrada, jsonb_populate_recordset(NULL::programas.ofertas_de_beca, datos->'ofertas') o;
CREATE TEMP TABLE compromisos AS
SELECT c.* FROM entrada, jsonb_populate_recordset(NULL::programas.compromisos_del_becario, datos->'compromisos') c;
CREATE TEMP TABLE versiones AS
SELECT v.* FROM entrada, jsonb_populate_recordset(NULL::programas.versiones_del_compromiso, datos->'versiones') v;
CREATE TEMP TABLE titulares AS
SELECT b.id, b.postulante_id, b.usuario_id, s.identificacion, b.oferta_de_origen_id, b.habilitado_en
FROM entrada, jsonb_populate_recordset(NULL::programas.becarios, datos->'becarios') b
JOIN ofertas o ON o.id = b.oferta_de_origen_id AND o.postulante_id = b.postulante_id
JOIN programas.postulaciones_seleccionadas s ON s.postulacion_id = o.postulacion_id;

DO $$
BEGIN
    IF (SELECT datos->>'pendientes' FROM entrada) IS DISTINCT FROM '0'
        OR EXISTS (SELECT FROM programas.outbox WHERE enviado_en IS NULL
            AND (tipo LIKE 'Oferta%' OR tipo LIKE 'Compromiso%' OR tipo = 'BecarioHabilitado')) THEN
        RAISE EXCEPTION 'Quedan mensajes de Otorgamiento sin conciliar';
    END IF;
    IF NOT EXISTS (SELECT FROM ofertas)
        OR EXISTS (SELECT FROM ofertas WHERE ciclo_id IS DISTINCT FROM (SELECT ciclo FROM entrada))
        OR EXISTS (SELECT FROM programas.ofertas_de_beca p WHERE p.ciclo_id = (SELECT ciclo FROM entrada)
            AND NOT EXISTS (SELECT FROM ofertas o WHERE o.id = p.id))
        OR EXISTS (
            SELECT FROM ofertas o
            LEFT JOIN programas.reservas_de_presupuesto r ON r.id = o.reserva_id
            LEFT JOIN programas.postulaciones_seleccionadas s ON s.postulacion_id = o.postulacion_id
            LEFT JOIN programas.historial_becas h ON h.beca_id = o.beca_id
            LEFT JOIN titulares t ON t.oferta_de_origen_id = o.id
            WHERE s.atendida_en IS NULL OR s.ciclo_id IS DISTINCT FROM o.ciclo_id
               OR s.postulante_id IS DISTINCT FROM o.postulante_id OR s.programa_id IS DISTINCT FROM o.programa_id
               OR r.oferta_original_id IS DISTINCT FROM o.id OR r.programa_id IS DISTINCT FROM o.programa_id
               OR r.monto_reservado IS DISTINCT FROM o.monto_por_periodo
               OR r.periodo_academico_id IS DISTINCT FROM o.periodo_academico_id
               OR r.estado IS DISTINCT FROM CASE WHEN o.estado IN ('Expirada','Rechazada') THEN 'Liberada' ELSE 'Vigente' END
               OR r.origen IS DISTINCT FROM CASE WHEN o.estado = 'Aceptada' THEN 'Beca' ELSE 'Oferta' END
               OR r.origen_id IS DISTINCT FROM COALESCE(o.beca_id, o.id)
               OR (o.estado = 'Aceptada' AND (h.estado IS DISTINCT FROM 'Activa' OR t.id IS NULL
                   OR h.postulante_id IS DISTINCT FROM o.postulante_id))
        ) THEN
        RAISE EXCEPTION 'El ciclo, las reservas, los titulares o el historial difieren';
    END IF;
    IF EXISTS (SELECT FROM compromisos c LEFT JOIN ofertas o ON c.oferta_id = o.id
            LEFT JOIN titulares t ON t.oferta_de_origen_id = o.id
            WHERE c.beca_id IS DISTINCT FROM o.beca_id OR c.becario_id IS DISTINCT FROM t.id)
        OR EXISTS (SELECT FROM versiones v WHERE NOT EXISTS (SELECT FROM compromisos c WHERE c.id = v.compromiso_id))
        OR EXISTS (SELECT FROM ofertas o WHERE o.estado = 'Aceptada' AND o.exige_compromiso
            AND NOT EXISTS (SELECT FROM compromisos c JOIN versiones v ON c.id = v.compromiso_id
                WHERE c.oferta_id = o.id AND c.estado = 'Aprobado' AND v.resultado = 'Aprobada')) THEN
        RAISE EXCEPTION 'Compromiso o versión sin conciliar';
    END IF;
END $$;

-- Solo se admite que una oferta pendiente haya recibido una respuesta.
-- La comparación completa posterior cancela incluso diferencias en campos no actualizados.
INSERT INTO programas.ofertas_de_beca AS p SELECT * FROM ofertas
ON CONFLICT (id) DO UPDATE SET estado = excluded.estado, beca_id = excluded.beca_id,
    respondida_en = excluded.respondida_en, motivo_de_rechazo = excluded.motivo_de_rechazo,
    version = excluded.version
WHERE p.estado = 'Emitida' AND excluded.estado IN ('Aceptada','Rechazada','Expirada')
    AND p.version + 1 = excluded.version;
INSERT INTO programas.becarios (id, postulante_id, usuario_id, identificacion, oferta_de_origen_id, habilitado_en)
SELECT * FROM titulares ON CONFLICT (id) DO NOTHING;
INSERT INTO programas.compromisos_del_becario SELECT * FROM compromisos ON CONFLICT (id) DO NOTHING;
INSERT INTO programas.versiones_del_compromiso SELECT * FROM versiones ON CONFLICT (id) DO NOTHING;

DO $$
BEGIN
    IF EXISTS (SELECT FROM ofertas o LEFT JOIN programas.ofertas_de_beca p USING (id)
            WHERE to_jsonb(p) IS DISTINCT FROM to_jsonb(o))
        OR EXISTS (SELECT FROM titulares t LEFT JOIN programas.becarios p USING (id)
            WHERE to_jsonb(p) IS DISTINCT FROM to_jsonb(t))
        OR EXISTS (SELECT FROM compromisos c LEFT JOIN programas.compromisos_del_becario p USING (id)
            WHERE to_jsonb(p) IS DISTINCT FROM to_jsonb(c))
        OR EXISTS (SELECT FROM versiones v LEFT JOIN programas.versiones_del_compromiso p USING (id)
            WHERE to_jsonb(p) IS DISTINCT FROM to_jsonb(v)) THEN
        RAISE EXCEPTION 'El retorno difiere de Gestión';
    END IF;
END $$;
SELECT (SELECT count(*) FROM ofertas), (SELECT count(*) FROM titulares),
    (SELECT count(*) FROM compromisos), (SELECT count(*) FROM versiones);
COMMIT;
