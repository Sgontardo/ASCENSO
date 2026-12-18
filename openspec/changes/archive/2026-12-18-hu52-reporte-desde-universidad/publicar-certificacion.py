"""Consulta la API académica configurada y entrega su certificación a Gestión de Becas."""

import json
import os
import sys
from urllib.error import HTTPError, URLError
from urllib.parse import urlencode, urlsplit
from urllib.request import HTTPRedirectHandler, Request, build_opener
from uuid import UUID


class SinRedirecciones(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


def endpoint(nombre):
    valor = os.environ[nombre]
    partes = urlsplit(valor)
    es_local = partes.hostname in {"127.0.0.1", "::1", "localhost"}
    if (partes.scheme != "https" and not (partes.scheme == "http" and es_local)) or not partes.hostname:
        raise ValueError(f"{nombre} debe usar HTTPS o apuntar a un servicio local de ensayo.")
    if partes.username is not None or partes.password is not None or partes.query or partes.fragment:
        raise ValueError(f"{nombre} debe contener solo el endpoint del servicio.")
    return valor.rstrip("/")


def enviar(etapa, url, metodo, contenido, tipo, token=None):
    headers = {"Content-Type": tipo, "Accept": "application/json"}
    if token:
        headers["Authorization"] = f"Bearer {token}"
    solicitud = Request(url, data=contenido, headers=headers, method=metodo)
    try:
        with build_opener(SinRedirecciones()).open(solicitud, timeout=15) as respuesta:
            contenido = respuesta.read(1_048_577)
    except HTTPError as error:
        raise RuntimeError(f"{etapa}: HTTP {error.code}.") from None
    except (URLError, TimeoutError):
        raise RuntimeError(f"{etapa}: servicio no disponible.") from None
    if len(contenido) > 1_048_576:
        raise ValueError(f"{etapa}: la respuesta excede 1 MiB.")
    return json.loads(contenido) if contenido else None


def publicar(solicitud):
    universidad = str(UUID(os.environ["REPORTE_UNIVERSIDAD_ID"]))
    beca = str(UUID(solicitud["becaId"]))
    periodo = str(UUID(solicitud["periodoAcademicoId"]))
    consulta = {
        "identificacion": solicitud["identificacion"],
        "periodo": solicitud["periodo"],
    }
    certificado = enviar("Consulta académica", endpoint("REPORTE_UNIVERSIDAD_URL"), "POST",
                        json.dumps(consulta).encode(), "application/json", os.environ["REPORTE_UNIVERSIDAD_TOKEN"])
    if not isinstance(certificado, dict) or str(UUID(certificado["universidadId"])) != universidad:
        raise ValueError("La certificación no pertenece a la universidad configurada.")
    if str(UUID(certificado["periodoAcademicoId"])) != periodo:
        raise ValueError("La certificación no corresponde al periodo solicitado.")
    if certificado["identificacion"] != consulta["identificacion"]:
        raise ValueError("La certificación no corresponde a la persona solicitada.")
    campos = (
        "version", "universidadId", "promedio", "escalaMaxima", "materiasAprobadas", "materiasReprobadas",
        "matriculaVigente", "referenciaDeCertificacion", "valores",
    )
    reporte = {campo: certificado[campo] for campo in campos}
    credenciales = urlencode({
        "grant_type": "client_credentials",
        "client_id": os.environ["REPORTE_GESTION_CLIENT_ID"],
        "client_secret": os.environ["REPORTE_GESTION_CLIENT_SECRET"],
    }).encode()
    jwt = enviar("Autenticación en Keycloak", endpoint("REPORTE_KEYCLOAK_TOKEN_URL"), "POST", credenciales,
                 "application/x-www-form-urlencoded")["access_token"]
    destino = endpoint("REPORTE_GESTION_URL") + f"/internos/becas/{beca}/periodos/{periodo}/reporte-certificado"
    enviar("Entrega de la certificación", destino, "PUT", json.dumps(reporte).encode(), "application/json", jwt)


if __name__ == "__main__":
    try:
        publicar(json.load(sys.stdin))
    except KeyError as error:
        sys.exit(f"Falta una clave obligatoria: {error.args[0]}.")
    except (ValueError, TypeError):
        sys.exit("La configuración, solicitud o respuesta académica tiene un formato inválido.")
    except RuntimeError as error:
        sys.exit(str(error))
    print("Gestión de Becas confirmó la entrega de la certificación.")
