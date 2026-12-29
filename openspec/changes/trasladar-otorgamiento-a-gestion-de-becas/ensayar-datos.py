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
               'BecarioHabilitado', 'CompromisoRequerido', 'CompromisoCargado',
               'CompromisoAprobado', 'CompromisoRechazado', 'CompromisoNoEntregadoATiempo');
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


def preparar_becas(usuario, origen, base_calendario, excluir_ofertas=None):
    excluir = set(excluir_ofertas or ())
    periodos = dict(
        (fila["id"], fila["codigo"]) for fila in consultar(usuario, base_calendario, """
            SELECT jsonb_build_object('id', id, 'codigo', codigo)
            FROM administracion.periodo_academico;
        """)
    )
    becas = [
        beca for beca in consultar(usuario, origen, """
            SELECT jsonb_build_object(
                'id', o.beca_id, 'oferta_id', o.id, 'becario_id', b.id, 'persona_id', o.postulante_id,
                'programa_id', o.programa_id, 'universidad_id', o.universidad_id,
                'periodo_academico_id', o.periodo_academico_id, 'monto_aprobado_del_periodo', o.monto_por_periodo,
                'moneda', 'USD', 'duracion_en_periodos', o.duracion_en_periodos,
                'compromiso_exigido', o.exige_compromiso,
                'compromiso_aprobado', o.exige_compromiso AND COALESCE(c.estado = 'Aprobado', false),
                'estado_compromiso', c.estado, 'estado_historial', h.estado
            )
            FROM programas.ofertas_de_beca o
            LEFT JOIN programas.becarios b ON b.postulante_id = o.postulante_id
            LEFT JOIN programas.compromisos_del_becario c ON c.beca_id = o.beca_id
            LEFT JOIN programas.historial_becas h ON h.beca_id = o.beca_id
            WHERE o.estado = 'Aceptada' ORDER BY o.id;
        """)
        if beca["oferta_id"] not in excluir
    ]
    for beca in becas:
        if beca["periodo_academico_id"] not in periodos:
            raise ValueError(f"Oferta {beca['oferta_id']}: período {beca['periodo_academico_id']} ausente en Administración.")
        if not beca["id"] or not beca["becario_id"] or beca.pop("estado_historial") not in ("Otorgada", "Activa"):
            raise ValueError(f"Oferta {beca['oferta_id']}: falta la identidad o el historial exige migrar transiciones.")
        if beca.pop("estado_compromiso") is None and beca["compromiso_exigido"]:
            raise ValueError(f"Oferta {beca['oferta_id']}: falta el compromiso obligatorio.")
        activa = not beca["compromiso_exigido"] or beca["compromiso_aprobado"]
        beca.update(periodo_actual=periodos[beca["periodo_academico_id"]],
                    estado="Activa" if activa else "Otorgada",
                    periodos_cubiertos=1 if activa else 0, version_de_estado=2 if activa else 1,
                    version_financiera=2 if activa else 1)
    return becas, periodos


def aplicar_exclusiones(origen, excluir_ofertas):
    if not excluir_ofertas:
        return origen, None
    objetivo = {str(uuid.UUID(valor)) for valor in excluir_ofertas}
    ofertas_origen = {fila["id"]: fila for fila in origen["ofertas"]}
    faltantes = sorted(objetivo - set(ofertas_origen))
    if faltantes:
        raise ValueError(f"Ofertas a excluir inexistentes en el origen: {faltantes}")

    ofertas_excluidas = sorted(objetivo)
    becas_excluidas = sorted(
        fila["beca_id"] for oid in ofertas_excluidas
        for fila in [ofertas_origen[oid]] if fila.get("beca_id")
    )
    compromisos_excluidos = sorted(
        fila["id"] for fila in origen["compromisos"] if fila["oferta_id"] in objetivo
    )
    set_compromisos = set(compromisos_excluidos)
    versiones_excluidas = sorted(
        fila["id"] for fila in origen["versiones"] if fila["compromiso_id"] in set_compromisos
    )
    set_versiones = set(versiones_excluidas)

    ofertas_incluidas = [fila for fila in origen["ofertas"] if fila["id"] not in objetivo]
    reservas_incluidas_ids = {fila["reserva_id"] for fila in ofertas_incluidas}
    reservas_excluidas_ids = {ofertas_origen[oid]["reserva_id"] for oid in ofertas_excluidas} - reservas_incluidas_ids

    filtrado = {
        "ofertas": ofertas_incluidas,
        "compromisos": [fila for fila in origen["compromisos"] if fila["id"] not in set_compromisos],
        "versiones": [fila for fila in origen["versiones"] if fila["id"] not in set_versiones],
        "reservas": [fila for fila in origen["reservas"] if fila["id"] in reservas_incluidas_ids],
    }
    reservas_conservadas = [
        {
            "id": r["id"],
            "programa_id": r["programa_id"],
            "origen": r["origen"],
            "origen_id": r["origen_id"],
            "oferta_original_id": r["oferta_original_id"],
            "estado": r["estado"],
            "monto_reservado": r["monto_reservado"],
            "monto_desembolsado": r["monto_desembolsado"],
            "ocupa_cupo": r["ocupa_cupo"],
        }
        for r in origen["reservas"] if r["id"] in reservas_excluidas_ids
    ]
    archivos_excluidos = {
        "cartas": [
            {"oferta_id": ofertas_origen[oid]["id"], "ruta": ofertas_origen[oid]["carta_ruta"],
             "tamano": ofertas_origen[oid]["carta_tamano"]}
            for oid in ofertas_excluidas
        ],
        "compromisos": [
            {"version_id": v["id"], "compromiso_id": v["compromiso_id"], "numero": v["numero"],
             "ruta": v["archivo_ruta"], "tamano": v["archivo_tamano"]}
            for v in origen["versiones"] if v["id"] in set_versiones
        ],
    }
    resumen = {
        "ofertas": ofertas_excluidas,
        "becas": becas_excluidas,
        "compromisos": compromisos_excluidos,
        "versiones": versiones_excluidas,
        "reservasConservadasEnOrigen": reservas_conservadas,
        "archivosExcluidos": archivos_excluidos,
    }
    return filtrado, resumen


def exigir_escritores_pausados():
    for contenedor, variable, valor in (
        ("ascenso-programas", "Otorgamiento__EscrituraPausada", "true"),
        ("ascenso-gestion-de-becas", "Otorgamiento__EscritorHabilitado", "false"),
    ):
        respuesta = subprocess.run(
            ["docker", "inspect", "--format", "{{json .Config.Env}}", contenedor],
            capture_output=True, check=True,
        )
        if f"{variable}={valor}" not in json.loads(respuesta.stdout):
            raise ValueError(f"{contenedor} debe tener {variable}={valor}.")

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
    cli.add_argument("--calendario", help="Base de Administración para importar también las becas aceptadas.")
    cli.add_argument("--excluir-oferta", action="append", default=[],
                     help="UUID de oferta a excluir del lote (excluye también su beca, compromiso y versiones).")
    cli.add_argument("--sha256-del-ensayo",
                     help="Autoriza la copia compartida solo si los escritores están pausados y coincide el lote ensayado.")
    args = cli.parse_args()
    if args.calendario and not args.tablas_de_dominio:
        cli.error("--calendario requiere --tablas-de-dominio.")
    if args.origen == args.destino:
        cli.error("Usa dos bases distintas para el ensayo.")
    corte = args.tablas_de_dominio and args.destino == "ascenso_seguimiento"
    if corte:
        if args.origen != "ascenso_programas" or args.calendario != "ascenso_identidad" or not args.sha256_del_ensayo:
            cli.error("El corte requiere Programas, Administración y la huella del lote verificado en ensayo.")
        try:
            exigir_escritores_pausados()
        except (ValueError, subprocess.CalledProcessError) as error:
            cli.error(str(error))
    elif (args.persistir_ensayo or args.tablas_de_dominio) and not args.destino.startswith("ascenso_seguimiento_ensayo_"):
        cli.error("La prueba con confirmación debe usar una base de ensayo.")
    exportacion, outbox = consultar(args.usuario, args.origen, EXPORTAR)
    if (args.exigir_outbox_conciliado or args.tablas_de_dominio) and outbox["pendientes"]:
        cli.error(f"El origen conserva eventos pendientes de Otorgamiento: {outbox['pendientes']}")
    contenido_origen = base64.b64decode(exportacion["instantanea"])
    origen_completo = json.loads(contenido_origen)
    try:
        origen, exclusiones = aplicar_exclusiones(origen_completo, args.excluir_oferta)
    except ValueError as error:
        cli.error(str(error))
    contenido = json.dumps(origen, sort_keys=True, separators=(",", ":")).encode("utf-8") if exclusiones else contenido_origen
    if corte and hashlib.sha256(contenido).hexdigest() != args.sha256_del_ensayo:
        cli.error("El lote compartido difiere del ensayo.")
    carga = base64.b64encode(contenido).decode("ascii")
    sql = IMPORTAR.replace("{carga}", carga)
    if args.tablas_de_dominio:
        try:
            becas, periodos = preparar_becas(
                args.usuario, args.origen, args.calendario,
                excluir_ofertas=exclusiones["ofertas"] if exclusiones else None,
            ) if args.calendario else (None, {})
        except ValueError as error:
            cli.error(str(error))
        resultado = importar_en_tablas_de_dominio(args.usuario, args.destino, sql, becas, exclusiones)
        salida = {
            "filasOrigen": {clase: len(filas) for clase, filas in origen_completo.items()},
            "filas": {clase: len(filas) for clase, filas in origen.items()},
            "incluidosIds": {
                **{clase: [fila["id"] for fila in filas] for clase, filas in origen.items()},
                **({"becas": [beca["id"] for beca in becas]} if becas is not None else {}),
            },
            "archivosIncluidos": {
                "cartas": [
                    {"oferta_id": o["id"], "estado": o["estado"], "ruta": o["carta_ruta"], "tamano": o["carta_tamano"]}
                    for o in origen["ofertas"]
                ],
                "compromisos": [
                    {"version_id": v["id"], "compromiso_id": v["compromiso_id"], "numero": v["numero"],
                     "ruta": v["archivo_ruta"], "tamano": v["archivo_tamano"]}
                    for v in origen["versiones"]
                ],
            },
            "sha256": hashlib.sha256(contenido).hexdigest(),
            "eventosPendientes": 0,
            **resultado,
        }
        if args.calendario:
            salida["periodosEnAdministracion"] = [
                {
                    "oferta_id": o["id"],
                    "estado": o["estado"],
                    "periodo_academico_id": o["periodo_academico_id"],
                    "codigoEnAdministracion": periodos.get(o["periodo_academico_id"]),
                }
                for o in origen["ofertas"]
            ]
        if exclusiones:
            salida["excluidos"] = exclusiones
        print(json.dumps(salida, ensure_ascii=False, indent=2))
        return
    if args.persistir_ensayo:
        copia, reversion = importar_y_revertir(args.usuario, args.destino, sql)
    else:
        copia, reversion = consultar(args.usuario, args.destino, sql)
    if copia != origen or not reversion["reversionComprobada"]:
        raise RuntimeError("La copia difiere de la instantánea o la reversión dejó tablas temporales.")
    salida = {
        "filas": {clase: len(filas) for clase, filas in origen.items()},
        "sha256": hashlib.sha256(contenido).hexdigest(),
        "eventosPendientes": len(outbox["pendientes"]),
        **reversion,
    }
    if exclusiones:
        salida["excluidos"] = exclusiones
    print(json.dumps(salida, ensure_ascii=False, indent=2))


def importar_en_tablas_de_dominio(usuario, base, sql, becas=None, exclusiones=None):
    tablas = {
        "ofertas": "ofertas_de_beca",
        "compromisos": "compromisos_del_becario",
        "versiones": "versiones_del_compromiso",
    }
    preparacion = sql[:sql.index("SELECT jsonb_build_object(\n    'ofertas', COALESCE(jsonb_agg")]
    if becas is not None:
        tablas["becas"] = "becas"
        carga_becas = base64.b64encode(json.dumps(becas).encode("utf-8")).decode("ascii")
        preparacion += f"""
        LOCK TABLE public.becas IN SHARE ROW EXCLUSIVE MODE;
        INSERT INTO registros (clase, id, datos)
        SELECT 'becas', (datos->>'id')::uuid, to_jsonb(jsonb_populate_record(NULL::public.becas, datos))
        FROM jsonb_array_elements(convert_from(decode('{carga_becas}', 'base64'), 'UTF8')::jsonb) AS datos;
        """
    antes_sql = ""
    lectura = ""
    copia = ""
    comprobaciones = ""
    for clase, tabla in tablas.items():
        antes_sql += f"""
        INSERT INTO conteos_previos VALUES ('{clase}', (SELECT count(*) FROM public.{tabla}));
        """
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
        if exclusiones and exclusiones.get(clase):
            ids_excluidos = ", ".join(f"'{eid}'::uuid" for eid in exclusiones[clase])
            comprobaciones += f"""
            IF EXISTS (SELECT FROM public.{tabla} WHERE id IN ({ids_excluidos})) THEN
                RAISE EXCEPTION 'La tabla {tabla} contiene un registro excluido';
            END IF;
            """
        lectura += f"""'{clase}', (SELECT count(*) FROM public.{tabla}
                    WHERE id IN (SELECT id FROM registros WHERE clase = '{clase}')),
                    '{clase}_total', (SELECT count(*) FROM public.{tabla}),
                    '{clase}_insertadas', ((SELECT count(*) FROM public.{tabla}) - (SELECT total FROM conteos_previos WHERE clase = '{clase}')), """

    [resultado] = consultar(usuario, base, preparacion + """
        LOCK TABLE public.ofertas_de_beca, public.compromisos_del_becario,
            public.versiones_del_compromiso IN SHARE ROW EXCLUSIVE MODE;
        CREATE TEMP TABLE conteos_previos (clase text PRIMARY KEY, total bigint NOT NULL);
    """ + antes_sql + copia + f"""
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
