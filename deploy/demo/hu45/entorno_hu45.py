"""Servicios locales y bases desechables para los recorridos de HU-45."""
import json
import os
import secrets
import socket
import subprocess
import tempfile
import time
import uuid
from contextlib import ExitStack, contextmanager
from pathlib import Path
from urllib.error import URLError
from urllib.parse import urlencode
from urllib.request import Request, urlopen


ROOT = Path(__file__).resolve().parents[3]


def docker(*args, **kwargs):
    return subprocess.check_output(["docker", *args], text=True, **kwargs).strip()


def disponible():
    with socket.socket() as s:
        s.bind(("127.0.0.1", 0))
        return s.getsockname()[1]


def esperar(consulta, segundos=120):
    fin = time.monotonic() + segundos
    while time.monotonic() < fin:
        try:
            if consulta():
                return
        except (URLError, ConnectionError):
            pass
        time.sleep(1)
    raise TimeoutError(f"No se cumplió la condición en {segundos}s")


@contextmanager
def entorno():
    with ExitStack() as recursos:
        def contenedor(puerto, imagen, opciones, comando=(), variables=None):
            nombre = "hu45-" + uuid.uuid4().hex[:12]
            variables = variables or {}
            entorno_docker = {**os.environ, **variables}
            opciones_env = [parte for nombre_variable in variables for parte in ("-e", nombre_variable)]
            docker("run", "--rm", "-d", "--name", nombre, "-p", f"127.0.0.1::{puerto}",
                   *opciones_env, *opciones, imagen, *comando, env=entorno_docker)
            recursos.callback(docker, "stop", nombre)
            return nombre, int(docker("port", nombre, f"{puerto}/tcp").split(":")[-1])

        clave = secrets.token_urlsafe(32)
        pg, puerto_pg = contenedor(5432, "postgres:16-alpine", [], variables={"POSTGRES_PASSWORD": clave})
        def sql(db, sentencia):
            return docker("exec", "-i", pg, "psql", "-XAtq", "-v", "ON_ERROR_STOP=1", "-U", "postgres",
                          "-d", db, input=sentencia)
        esperar(lambda: subprocess.run(["docker", "exec", pg, "pg_isready", "-U", "postgres"],
                                       capture_output=True).returncode == 0)
        for db in ["gestion", "pagos"]:
            sql("postgres", f"CREATE DATABASE {db}")
        realm = ROOT / "deploy/keycloak/realm-ascenso.json"
        _, puerto_kc = contenedor(8080, "quay.io/keycloak/keycloak:26.0",
            ["--mount", f"type=bind,source={realm},target=/opt/keycloak/data/import/realm.json,readonly"],
            ["start-dev", "--import-realm"],
            variables={"KC_BOOTSTRAP_ADMIN_USERNAME":"local", "KC_BOOTSTRAP_ADMIN_PASSWORD":clave})
        kc = f"http://127.0.0.1:{puerto_kc}"
        esperar(lambda: urlopen(kc + "/realms/ascenso").status == 200)
        def token(realm, **campos):
            return json.load(urlopen(kc + "/realms/" + realm + "/protocol/openid-connect/token",
                                     urlencode(campos).encode()))["access_token"]
        admin = token("master", grant_type="password", client_id="admin-cli", username="local", password=clave)
        def administrar(ruta):
            return json.load(urlopen(Request(kc + "/admin/realms/ascenso/" + ruta,
                                             headers={"Authorization": "Bearer " + admin})))
        cliente = "gestion-becas-desembolsos"
        secreto = administrar("clients/" + administrar("clients?clientId=" + cliente)[0]["id"] + "/client-secret")["value"]
        tmp = Path(recursos.enter_context(tempfile.TemporaryDirectory()))
        def api(nombre, db, url, opciones):
            proyecto = ROOT / "src" / nombre / f"Ascenso.{nombre}.Api"
            log = recursos.enter_context((tmp / (nombre+".log")).open("w", encoding="utf-8"))
            env = {**os.environ, "ASPNETCORE_ENVIRONMENT":"Development", "ASPNETCORE_URLS":url,
                   "POSTGRES_HOST":"127.0.0.1", "POSTGRES_PORT":str(puerto_pg), "POSTGRES_DB":db,
                   "POSTGRES_USER":"postgres", "POSTGRES_PASSWORD":clave, "KEYCLOAK_URL":kc,
                   "KEYCLOAK_REALM":"ascenso", "KEYCLOAK_AUDIENCIA":"desembolsos-api",
                   "EVENTOS_DESTINOS":"", nombre+"__AplicarMigracionesAlIniciar":"true", **opciones}
            proc = subprocess.Popen(["dotnet", str(proyecto / "bin/Debug/net8.0" / (proyecto.name+".dll"))],
                                    cwd=proyecto, env=env, stdout=log, stderr=log)
            def detener():
                proc.terminate()
                proc.wait(timeout=15)
            recursos.callback(detener)
            def listo():
                if proc.poll() is not None:
                    raise RuntimeError(f"No arrancó {nombre}")
                return urlopen(url+"/swagger/v1/swagger.json").status == 200
            esperar(listo)
        yield recursos, sql, api, kc, admin, token, cliente, secreto
