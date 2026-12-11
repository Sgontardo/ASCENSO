"""Contrasta una instantánea de Otorgamiento con una copia de Gestión en PostgreSQL."""

import argparse
import base64
import hashlib
import json
import subprocess
import uuid


EXPORTAR = """
BEGIN TRANSACTION ISOLATION LEVEL REPEATABLE READ READ ONLY;
SELECT jsonb_build_object('instantanea', encode(convert_to(datos::text, 'UTF8'), 'base64'))
FROM (SELECT jsonb_build_object(
    'ofertas', COALESCE((SELECT jsonb_agg(to_jsonb(o) ORDER BY o.id)
        FROM programas.ofertas_de_beca AS o), '[]'::jsonb),
    'compromisos', COALESCE((SELECT jsonb_agg(to_jsonb(c) ORDER BY c.id)
        FROM programas.compromisos_del_becario AS c), '[]'::jsonb),
    'versiones', COALESCE((SELECT jsonb_agg(to_jsonb(v) ORDER BY v.id)
        FROM programas.versiones_del_compromiso AS v), '[]'::jsonb),
    'reservas', COALESCE((SELECT jsonb_agg(to_jsonb(r) ORDER BY r.id)
        FROM programas.reservas_de_presupuesto AS r
        WHERE EXISTS (SELECT FROM programas.ofertas_de_beca AS o WHERE o.reserva_id = r.id)), '[]'::jsonb)) AS datos
) AS exportacion;
SELECT jsonb_build_object('pendientes', COALESCE(jsonb_agg(jsonb_build_object(
    'id', id, 'tipo', tipo) ORDER BY ocurrido_en, id), '[]'::jsonb))
FROM programas.outbox
WHERE enviado_en IS NULL
  AND tipo IN ('OfertaEmitida', 'OfertaAceptada', 'OfertaRechazada', 'OfertaExpirada',
               'CompromisoAprobado', 'CompromisoRechazado');
COMMIT;
"""

IMPORTAR = r"""
BEGIN;
CREATE TEMP TABLE entrada (codificada text);
INSERT INTO entrada VALUES ('{carga}');
CREATE TEMP TABLE registros (
    clase text NOT NULL,
    id uuid NOT NULL,
    datos jsonb NOT NULL,
    PRIMARY KEY (clase, id)
);
WITH instantanea AS (
    SELECT convert_from(decode(codificada, 'base64'), 'UTF8')::jsonb AS datos FROM entrada
)
INSERT INTO registros
SELECT grupo.key, (fila->>'id')::uuid, fila
FROM instantanea, jsonb_each(datos) AS grupo, jsonb_array_elements(grupo.value) AS fila;

DO $$
BEGIN
    IF EXISTS (
        SELECT FROM registros AS oferta
        LEFT JOIN registros AS reserva ON reserva.clase = 'reservas'
            AND reserva.id = (oferta.datos->>'reserva_id')::uuid
        WHERE oferta.clase = 'ofertas'
            AND (reserva.id IS NULL
                OR reserva.datos->>'programa_id' IS DISTINCT FROM oferta.datos->>'programa_id'
                OR reserva.datos->>'oferta_original_id' IS DISTINCT FROM oferta.id::text
                OR (oferta.datos->>'estado' = 'Aceptada'
                    AND (oferta.datos->>'beca_id' IS NULL
                        OR reserva.datos->>'origen' IS DISTINCT FROM 'Beca'
                        OR reserva.datos->>'origen_id' IS DISTINCT FROM oferta.datos->>'beca_id'))
                OR (oferta.datos->>'estado' = 'Emitida'
                    AND (reserva.datos->>'origen' IS DISTINCT FROM 'Oferta'
                        OR reserva.datos->>'estado' IS DISTINCT FROM 'Vigente'))
                OR (oferta.datos->>'estado' IN ('Rechazada', 'Expirada')
                    AND reserva.datos->>'estado' IS DISTINCT FROM 'Liberada'))
    ) OR EXISTS (
        SELECT FROM registros AS compromiso
        LEFT JOIN registros AS oferta ON oferta.clase = 'ofertas'
            AND oferta.id = (compromiso.datos->>'oferta_id')::uuid
        WHERE compromiso.clase = 'compromisos'
            AND (oferta.id IS NULL
                OR oferta.datos->>'beca_id' IS DISTINCT FROM compromiso.datos->>'beca_id'
                OR oferta.datos->>'programa_id' IS DISTINCT FROM compromiso.datos->>'programa_id')
    ) OR EXISTS (
        SELECT FROM registros AS version
        LEFT JOIN registros AS compromiso ON compromiso.clase = 'compromisos'
            AND compromiso.id = (version.datos->>'compromiso_id')::uuid
        WHERE version.clase = 'versiones' AND compromiso.id IS NULL
    ) THEN
        RAISE EXCEPTION 'La copia contiene referencias incoherentes de Otorgamiento';
    END IF;
END $$;

SELECT jsonb_build_object(
    'ofertas', COALESCE(jsonb_agg(datos ORDER BY id) FILTER (WHERE clase = 'ofertas'), '[]'::jsonb),
    'compromisos', COALESCE(jsonb_agg(datos ORDER BY id) FILTER (WHERE clase = 'compromisos'), '[]'::jsonb),
    'versiones', COALESCE(jsonb_agg(datos ORDER BY id) FILTER (WHERE clase = 'versiones'), '[]'::jsonb),
    'reservas', COALESCE(jsonb_agg(datos ORDER BY id) FILTER (WHERE clase = 'reservas'), '[]'::jsonb))
FROM registros;
ROLLBACK;
SELECT jsonb_build_object('reversionComprobada', to_regclass('pg_temp.registros') IS NULL);
"""


def consultar(usuario, base, sql):
    comando = [
        "docker", "compose", "exec", "-T", "-e", "PGCLIENTENCODING=UTF8", "postgres",
        "psql", "-XqAt", "--set=ON_ERROR_STOP=1", "--username", usuario, "--dbname", base,
    ]
    respuesta = subprocess.run(comando, input=sql.encode("utf-8"), capture_output=True)
    if respuesta.returncode:
        raise RuntimeError(respuesta.stderr.decode("utf-8", errors="replace").strip())
    return [json.loads(linea) for linea in respuesta.stdout.decode("utf-8").splitlines() if linea.strip()]


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--usuario", required=True)
    cli.add_argument("--origen", required=True)
    cli.add_argument("--destino", required=True)
    modo = cli.add_mutually_exclusive_group()
    modo.add_argument("--persistir-ensayo", action="store_true",
                     help="Confirma la copia en el esquema de ensayo y verifica su reversión desde otra conexión.")
    modo.add_argument("--tablas-de-dominio", action="store_true",
                      help="Confirma la copia en las tablas de ofertas y compromisos de una base aislada de Gestión.")
    cli.add_argument("--exigir-outbox-conciliado", action="store_true",
                     help="Detiene la copia si quedan mensajes de Otorgamiento pendientes en el origen.")
    args = cli.parse_args()
    if args.origen == args.destino:
        cli.error("Usa dos bases distintas para el ensayo.")
    if (args.persistir_ensayo or args.tablas_de_dominio) and not args.destino.startswith("ascenso_seguimiento_ensayo_"):
        cli.error("La prueba con confirmación debe usar una base de ensayo.")

    exportacion, outbox = consultar(args.usuario, args.origen, EXPORTAR)
    if (args.exigir_outbox_conciliado or args.tablas_de_dominio) and outbox["pendientes"]:
        cli.error(f"El origen conserva eventos pendientes de Otorgamiento: {outbox['pendientes']}")
    contenido = base64.b64decode(exportacion["instantanea"])
    origen = json.loads(contenido)
    carga = base64.b64encode(contenido).decode("ascii")
    sql = IMPORTAR.replace("{carga}", carga)
    if args.tablas_de_dominio:
        resultado = importar_en_tablas_de_dominio(args.usuario, args.destino, sql)
        print(json.dumps({
            "filas": {clase: len(filas) for clase, filas in origen.items()},
            "sha256": hashlib.sha256(contenido).hexdigest(),
            "eventosPendientes": 0,
            **resultado,
        }, ensure_ascii=False, indent=2))
        return
    if args.persistir_ensayo:
        copia, reversion = importar_y_revertir(args.usuario, args.destino, sql)
    else:
        copia, reversion = consultar(args.usuario, args.destino, sql)
    if copia != origen or not reversion["reversionComprobada"]:
        raise RuntimeError("La copia difiere de la instantánea o la reversión dejó tablas temporales.")
    print(json.dumps({
        "filas": {clase: len(filas) for clase, filas in origen.items()},
        "sha256": hashlib.sha256(contenido).hexdigest(),
        "eventosPendientes": len(outbox["pendientes"]),
        **reversion,
    }, ensure_ascii=False, indent=2))


def importar_en_tablas_de_dominio(usuario, base, sql):
    tablas = {
        "ofertas": "ofertas_de_beca",
        "compromisos": "compromisos_del_becario",
        "versiones": "versiones_del_compromiso",
    }
    preparacion = sql[:sql.index("SELECT jsonb_build_object(\n    'ofertas', COALESCE(jsonb_agg")]
    lectura = ""
    copia = ""
    comprobaciones = ""
    for clase, tabla in tablas.items():
        copia += f"""
        INSERT INTO public.{tabla}
        SELECT (jsonb_populate_record(NULL::public.{tabla}, datos)).*
        FROM registros WHERE clase = '{clase}'
        ON CONFLICT (id) DO NOTHING;
        """
        comprobaciones += f"""
        IF EXISTS (
            SELECT FROM registros r LEFT JOIN public.{tabla} t ON t.id = r.id
            WHERE r.clase = '{clase}' AND to_jsonb(t) IS DISTINCT FROM r.datos
        ) THEN
            RAISE EXCEPTION 'La tabla {tabla} no coincide con el origen';
        END IF;
        """
        lectura += f"""'{clase}', (SELECT count(*) FROM public.{tabla}
                    WHERE id IN (SELECT id FROM registros WHERE clase = '{clase}')), """

    [resultado] = consultar(usuario, base, preparacion + """
        LOCK TABLE public.ofertas_de_beca, public.compromisos_del_becario,
            public.versiones_del_compromiso IN SHARE ROW EXCLUSIVE MODE;
    """ + copia + f"""
        DO $$ BEGIN {comprobaciones} END $$;
        SELECT jsonb_build_object({lectura}'filasIdenticas', true);
        COMMIT;
        """)
    return {"tablasDeGestion": resultado}


def importar_y_revertir(usuario, base, sql):
    lote = uuid.uuid4()
    guardar = f"""
    CREATE SCHEMA IF NOT EXISTS ensayo_importacion;
    CREATE TABLE IF NOT EXISTS ensayo_importacion.registros (
        lote uuid NOT NULL, clase text NOT NULL, id uuid NOT NULL, datos jsonb NOT NULL,
        PRIMARY KEY (lote, clase, id)
    );
    INSERT INTO ensayo_importacion.registros SELECT '{lote}', clase, id, datos FROM registros;
    COMMIT;
    """
    consultar(usuario, base, sql.split("ROLLBACK;", 1)[0] + guardar)
    lectura = """
    SELECT jsonb_build_object(
        'ofertas', COALESCE(jsonb_agg(datos ORDER BY id) FILTER (WHERE clase = 'ofertas'), '[]'::jsonb),
        'compromisos', COALESCE(jsonb_agg(datos ORDER BY id) FILTER (WHERE clase = 'compromisos'), '[]'::jsonb),
        'versiones', COALESCE(jsonb_agg(datos ORDER BY id) FILTER (WHERE clase = 'versiones'), '[]'::jsonb),
        'reservas', COALESCE(jsonb_agg(datos ORDER BY id) FILTER (WHERE clase = 'reservas'), '[]'::jsonb))
    FROM ensayo_importacion.registros WHERE lote = '{lote}';
    """
    try:
        [copia] = consultar(usuario, base, lectura.replace("{lote}", str(lote)))
    finally:
        consultar(usuario, base, f"DELETE FROM ensayo_importacion.registros WHERE lote = '{lote}';")
    [reversion] = consultar(usuario, base, f"""
        SELECT jsonb_build_object('reversionComprobada', NOT EXISTS (
            SELECT FROM ensayo_importacion.registros WHERE lote = '{lote}'));
        """)
    return copia, reversion


if __name__ == "__main__":
    main()
