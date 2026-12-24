"""Entrega C1 con pérdida de respuesta tras el commit."""
import json
import threading
import uuid
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.error import HTTPError
from urllib.request import Request, urlopen

from entorno_hu45 import disponible, entorno, esperar


def ejecutar():
    with entorno() as (recursos, sql, api, _, _, token, cliente, secreto):
        host_d = f"http://127.0.0.1:{disponible()}"
        ruta = "/internos/eventos"
        entregas = []
        class Proxy(BaseHTTPRequestHandler):
            def log_message(self, *args):
                pass
            def do_POST(self):
                if self.headers.get("Transfer-Encoding", "").lower() == "chunked":
                    partes = []
                    while True:
                        longitud = int(self.rfile.readline().split(b";", 1)[0], 16)
                        if longitud == 0:
                            self.rfile.readline()
                            break
                        partes.append(self.rfile.read(longitud))
                        assert self.rfile.read(2) == b"\r\n"
                    cuerpo = b"".join(partes)
                else:
                    cuerpo = self.rfile.read(int(self.headers["Content-Length"]))
                req = Request(host_d + ruta, cuerpo, {"Content-Type": "application/json",
                              "Authorization": self.headers.get("Authorization", "")})
                try:
                    estado = urlopen(req).status
                except HTTPError as exc:
                    estado = exc.code
                entregas.append((json.loads(cuerpo)["eventoId"], estado))
                if len(entregas) == 1 and estado == 202:
                    self.close_connection = True
                    return
                self.send_response(estado)
                self.end_headers()
        proxy = ThreadingHTTPServer(("127.0.0.1", 0), Proxy)
        threading.Thread(target=proxy.serve_forever, daemon=True).start()
        recursos.callback(proxy.server_close)
        recursos.callback(proxy.shutdown)
        api("Desembolsos", "pagos", host_d, {"Hangfire__Habilitado":"false"})
        api("GestionDeBecas", "gestion", f"http://127.0.0.1:{disponible()}",
            {"Hangfire__Habilitado":"true", "GESTION_BECAS_DESEMBOLSOS_CLIENT_ID":cliente,
             "GESTION_BECAS_DESEMBOLSOS_CLIENT_SECRET":secreto,
             "GESTION_BECAS_DESEMBOLSOS_EVENTOS_URL":f"http://127.0.0.1:{proxy.server_port}"+ruta})
        nuevo = lambda: str(uuid.uuid4())
        beca, becario, programa, v3 = nuevo(), nuevo(), nuevo(), nuevo()
        comun = dict(becaId=beca,becarioId=becario,programaId=programa,personaId=nuevo(),instante="2027-01-10T12:00:00Z")
        base = dict(**comun, periodo="2026-1", montoAprobadoDelPeriodo=600, moneda="USD",
                    universidadId=nuevo(),compromisoExigido=False)
        sql("pagos", f"""INSERT INTO desembolsos.becas_para_pagos
            (beca_id,becario_id,programa_id,estado,monto_aprobado_del_periodo,moneda,periodo,periodo_anio,
             periodo_numero,compromiso_exigido,compromiso_aprobado,version_de_estado,actualizada_en)
            VALUES ('{beca}','{becario}','{programa}','Suspendida',600,'USD','2026-1',2026,1,false,false,3,now())""")
        for tipo, identificador, datos, procesado in [
            ("BecaOtorgada", nuevo(), dict(**base,versionDeEstado=1), "now()"),
            ("BecaActivada", nuevo(), dict(**base,versionDeEstado=2), "now()"),
            ("BecaSuspendida", v3, dict(**comun,versionDeEstado=3,versionFinancieraAnterior=2,
             suspensionId=nuevo(),tipo="PorIncumplimientoORevision",motivo="Revision",accionEsperada="Informe",
             revisionIndefinida=True), "NULL")]:
            if tipo == "BecaSuspendida":
                jwt = token("ascenso", grant_type="client_credentials", client_id=cliente, client_secret=secreto)
                sobre = dict(eventoId=v3, tipo=tipo, origen="Ascenso.GestionDeBecas",
                             ocurridoEn=datos["instante"], correlacion=beca, contenido=datos)
                solicitud = Request(host_d + ruta, json.dumps(sobre).encode(),
                                    {"Authorization": "Bearer " + jwt, "Content-Type": "application/json"})
                with urlopen(solicitud) as respuesta:
                    assert respuesta.status == 202
                assert sql("pagos", f"SELECT diagnostico FROM desembolsos.suspensiones_pendientes WHERE evento_id='{v3}'") == "HU45.BaseFinancieraSinEvidencia"
                assert sql("pagos", f"SELECT count(*) FROM desembolsos.eventos_procesados WHERE manejador='beca-suspendida' AND evento_id='{v3}'") == "0"
            sql("gestion", f"""INSERT INTO outbox_mensajes
                (id,tipo,origen,ocurrido_en,correlacion,contenido,creado_en,procesado_en,intentos)
                VALUES ('{identificador}','{tipo}','Ascenso.GestionDeBecas',now(),'{beca}',
                '{json.dumps(datos)}',now(),{procesado},0)""")
        esperar(lambda: sql("gestion",f"SELECT procesado_en IS NOT NULL FROM outbox_mensajes WHERE id='{v3}'")=="t",180)
        assert entregas == [(v3,202),(v3,202)], entregas
        assert sql("pagos",f"SELECT version_financiera FROM desembolsos.becas_para_pagos WHERE beca_id='{beca}'")=="3"
        assert sql("pagos",f"SELECT count(*) FROM desembolsos.eventos_procesados WHERE manejador='beca-suspendida' AND evento_id='{v3}'")=="1"
        assert sql("pagos", f"SELECT count(*) FROM desembolsos.suspensiones_pendientes WHERE evento_id='{v3}'") == "0"
        print("C1 OK: JWT real, evidencia v1/v2 del outbox, respuesta perdida y una sola aplicación")


if __name__ == "__main__":
    ejecutar()
