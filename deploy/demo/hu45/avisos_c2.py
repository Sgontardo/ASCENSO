"""Cierre HU-45 desde el POST del coordinador hasta los centros de notificaciones."""
import hashlib
import hmac
import json
import secrets
import threading
import time
import uuid
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.request import Request, urlopen

from entorno_hu45 import disponible, entorno, esperar


def nuevo():
    return str(uuid.uuid4())


def solicitar(url, jwt, datos=None, metodo=None):
    cuerpo = json.dumps(datos).encode() if datos is not None else None
    with urlopen(Request(url, cuerpo, {"Authorization": "Bearer " + jwt, "Content-Type": "application/json"},
                         method=metodo), timeout=15) as respuesta:
        contenido = respuesta.read()
        return json.loads(contenido) if contenido else None


def ejecutar():
    with entorno() as (recursos, sql, api, kc, admin, token, cliente, secreto):
        admin_url = kc + "/admin/realms/ascenso/"
        web = solicitar(admin_url + "clients?clientId=ascenso-web", admin)[0]
        web["directAccessGrantsEnabled"] = True
        solicitar(admin_url + "clients/" + web["id"], admin, web, "PUT")

        def usuario(rol):
            nombre = "prueba-" + nuevo()
            clave = secrets.token_urlsafe(25)
            semilla = secrets.token_hex(16)
            credenciales = [
                {"type": "password", "value": clave, "temporary": False},
                {"type": "otp", "secretData": json.dumps({"value": semilla}),
                 "credentialData": json.dumps({"subType": "totp", "digits": 6, "period": 30,
                                               "algorithm": "HmacSHA1", "counter": 0})}]
            identificador = nuevo()
            solicitar(admin_url + "partialImport", admin, {"ifResourceExists": "FAIL", "users": [
                dict(id=identificador, username=nombre, enabled=True, emailVerified=True,
                     firstName="Prueba", lastName="HU45", email=nombre+"@example.test",
                     credentials=credenciales, realmRoles=[rol])]})

            def sesion():
                mac = hmac.new(semilla.encode(), (int(time.time()) // 30).to_bytes(8, "big"), hashlib.sha1).digest()
                i = mac[-1] & 15
                codigo = (int.from_bytes(mac[i:i+4], "big") & 0x7fffffff) % 1000000
                return token("ascenso", client_id="ascenso-web", grant_type="password", username=nombre,
                             password=clave, totp=f"{codigo:06}")
            cuenta = solicitar(admin_url + "users?exact=true&username=" + nombre, admin)[0]["id"]
            return cuenta, sesion

        _, coordinador = usuario("Coordinador")
        _, integracion = usuario("Integracion")
        cuenta_becario, sesion_becario = usuario("Becario")
        becario = nuevo()
        cuenta_finanzas, sesion_finanzas = usuario("AdministradorFinanciero")
        c, d, g = [f"http://127.0.0.1:{disponible()}" for _ in range(3)]
        class AutorizacionDePrueba(BaseHTTPRequestHandler):
            def log_message(self, *args):
                pass
            def do_POST(self):
                if self.path != "/internos/autorizacion/decidir":
                    return self.send_error(404)
                self.send_response(200)
                self.send_header("Content-Type", "application/json")
                self.end_headers()
                self.wfile.write(b'{"permitido":true}')
        permisos = ThreadingHTTPServer(("127.0.0.1", 0), AutorizacionDePrueba)
        threading.Thread(target=permisos.serve_forever, daemon=True).start()
        recursos.callback(permisos.server_close)
        recursos.callback(permisos.shutdown)
        sql("postgres", "CREATE DATABASE avisos")
        api("Comunicaciones", "avisos", c, {
            "KEYCLOAK_AUDIENCIA": "comunicaciones-api",
            "Hangfire__Habilitado": "true",
            "DirectorioDeDestinatarios__UsarSimulado": "true",
            "DirectorioSimulado__Contactos__0__Id": becario,
            "DirectorioSimulado__Contactos__0__CuentaId": cuenta_becario,
            "DirectorioSimulado__Contactos__0__Nombre": "Becario HU45",
            "DirectorioSimulado__Contactos__0__Correo": "becario@example.test",
            "DirectorioSimulado__Contactos__1__Id": cuenta_finanzas,
            "DirectorioSimulado__Contactos__1__Nombre": "Finanzas HU45",
            "DirectorioSimulado__Contactos__1__Correo": "finanzas@example.test",
            "DirectorioSimulado__Roles__AdministradorFinanciero__0": cuenta_finanzas,
        })
        solicitar(c+"/internos/eventos", integracion(), dict(eventoId=nuevo(), tipo="BecarioHabilitado",
            origen="Ascenso.Programas", contenido=dict(becarioId=becario, usuarioId=cuenta_becario)))
        def credenciales_eventos(cliente_id, prefijo):
            uid = solicitar(admin_url + "clients?clientId=" + cliente_id, admin)[0]["id"]
            valor = solicitar(admin_url + "clients/" + uid + "/client-secret", admin)["value"]
            return {prefijo + "_CLIENT_ID": cliente_id, prefijo + "_CLIENT_SECRET": valor}

        api("Desembolsos", "pagos", d, {
            **credenciales_eventos("desembolsos-eventos", "DESEMBOLSOS_EVENTOS"),
            "Hangfire__Habilitado":"true", "EVENTOS_DESTINOS":c+"/internos/eventos"})
        api("GestionDeBecas", "gestion", g, {
            **credenciales_eventos("gestion-becas-eventos", "GESTION_BECAS_EVENTOS"),
            "KEYCLOAK_AUDIENCIA":"seguimiento-api",
            "Hangfire__Habilitado":"true", "EVENTOS_DESTINOS":c+"/internos/eventos",
            "GESTION_BECAS_DESEMBOLSOS_EVENTOS_URL":d+"/internos/eventos",
            "GESTION_BECAS_DESEMBOLSOS_CLIENT_ID":cliente, "GESTION_BECAS_DESEMBOLSOS_CLIENT_SECRET":secreto,
            "AREA7_AUTORIZACION_URL":f"http://127.0.0.1:{permisos.server_port}"})
        beca = nuevo()
        solicitar(g+"/internos/eventos", integracion(), dict(eventoId=nuevo(), tipo="OfertaAceptada", origen="Ascenso.Programas",
            contenido=dict(becaId=beca, ofertaId=nuevo(), programaId=nuevo(), personaId=nuevo(), postulanteId=nuevo(),
                           becarioId=becario, universidadId=nuevo(), periodoAcademicoId=nuevo(), periodo="2026-2",
                           montoPorPeriodo=600, duracionEnPeriodos=2, exigeCompromiso=False)))
        esperar(lambda: sql("pagos", f"SELECT version_financiera FROM desembolsos.becas_para_pagos WHERE beca_id='{beca}'")=="2", 180)
        programados = []
        detenido = nuevo()
        for n in [1, 2]:
            cal = nuevo()
            sql("pagos", f"""INSERT INTO desembolsos.calendarios_de_desembolsos
                (calendario_id,beca_id,becario_id,periodo,periodo_anio,periodo_numero,modalidad,monto_aprobado,moneda,creado_en,actualizado_en)
                VALUES ('{cal}','{beca}','{becario}','2026-{n}',2026,{n},'Mensual',600,'USD',now(),now())""")
            programados.append(nuevo())
            filas = [(programados[-1], "Programado")]
            if n == 1:
                filas.append((detenido, "Detenido"))
            for pago, estado in filas:
                sql("pagos", f"""INSERT INTO desembolsos.desembolsos
                    (desembolso_id,calendario_id,monto,fecha_programada,destinatario_tipo,destinatario_id,estado)
                    VALUES ('{pago}','{cal}',100,'2027-02-01','Becario','{becario}','{estado}')""")
        solicitar(g+f"/api/seguimiento/becas/{beca}/suspender", coordinador(),
                  dict(motivo="Revisión académica", accionEsperada="Presentar informe", revisionIndefinida=True))
        bandeja = c + "/api/comunicaciones/notificaciones"
        jwt_b, jwt_f = sesion_becario(), sesion_finanzas()
        def avisos(jwt, tipo):
            return [n for n in solicitar(bandeja, jwt)["notificaciones"] if n["tipo"] == tipo]
        try:
            esperar(lambda: avisos(jwt_f, "DesembolsosDetenidosPorSuspension") and avisos(jwt_b, "BecaSuspendida"), 240)
        except TimeoutError:
            for base, consulta in [
                ("gestion", "SELECT tipo,procesado_en IS NOT NULL,intentos FROM outbox_mensajes"),
                ("pagos", "SELECT tipo_evento,procesado_en IS NOT NULL,intentos FROM desembolsos.outbox"),
                ("avisos", "SELECT tipo,procesado_en IS NOT NULL FROM comunicaciones.eventos_recibidos"),
                ("avisos", "SELECT tipo,count(*) FROM comunicaciones.notificacion GROUP BY tipo")]:
                print(base, sql(base, consulta), flush=True)
            raise
        [al_becario] = avisos(jwt_b, "BecaSuspendida")
        [a_finanzas] = avisos(jwt_f, "DesembolsosDetenidosPorSuspension")
        assert "Revisión académica" in al_becario["queOcurrio"] and "indefinida" in al_becario["queOcurrio"]
        assert "Presentar informe" in str(al_becario["accionEsperada"])
        assert all(p in a_finanzas["queOcurrio"] for p in programados) and detenido not in a_finanzas["queOcurrio"]
        print("C2 OK: POST con OTP, dos calendarios, un aviso por centro y exclusión del previamente detenido.")


if __name__ == "__main__":
    ejecutar()
