# -*- coding: utf-8 -*-
"""Genera el libro maestro de certificación de ASCENSO (80 HU + seguridad 401/403).

Requiere openpyxl 3.1 o superior. Lee las fuentes reales del repositorio:
  - docs/historias-de-usuario-completas-ascenso.md
  - docs/seguridad/matriz-roles.md
  - deploy/demo/datos/areas1-2-3-demo.json
  - deploy/demo/datos/areas4-5-demo.json
  - deploy/demo/datos/areas6-7-demo.json
  - deploy/demo/preparar-entorno-demo.ps1 (referencia del flujo de arranque)

No contiene contraseñas, secretos ni tokens. El resultado es:
  deploy/demo/excel/ASCENSO-Certificacion-80-HU.xlsx
"""
from __future__ import annotations

import json
import math
import re
from pathlib import Path

from openpyxl import Workbook, load_workbook
from openpyxl.styles import Alignment, Border, Font, PatternFill, Side
from openpyxl.utils import get_column_letter
from openpyxl.worksheet.datavalidation import DataValidation

# ---------------------------------------------------------------------------
# Rutas y constantes
# ---------------------------------------------------------------------------
BASE = Path(__file__).resolve().parent
RAIZ = BASE.parents[2]
HU_MD = RAIZ / "docs" / "historias-de-usuario-completas-ascenso.md"
MATRIZ_MD = RAIZ / "docs" / "seguridad" / "matriz-roles.md"
DATOS = BASE.parent / "datos"
SALIDA = BASE / "ASCENSO-Certificacion-80-HU.xlsx"

PROGRAMA_DEMO = "8a2c5d10-3b4e-4f61-8c70-00000000c0a1"

AZUL = "16354B"
TURQUESA = "087E78"
CLARO = "E5F5F2"
ALTERNO = "F4F8FA"
BORDE = "D4E2E8"
BLANCO = "FFFFFF"

ESTADOS = "Pendiente,Aprobado,Fallido,Bloqueado"
FUENTE = "Calibri"

AREAS = [
    "Área 1 · Postulaciones",
    "Área 2 · Evaluación",
    "Área 3 · Programas",
    "Área 4 · Desembolsos",
    "Área 5 · Gestión de Becas",
    "Área 6 · Comunicaciones y Reportería",
    "Área 7 · Administración",
]

CUENTAS_DEMO = [
    (
        "direccion.demo@ascenso.test",
        "Direccion",
        "Sí (TOTP)",
        "Todos los programas · Dirección de la Fundación",
        "Aprueba programas, gestiona usuarios/tipos/calendario, consulta bitácora, indicadores, reportes de impacto y consolidado.",
    ),
    (
        "coordinador.demo@ascenso.test",
        "Coordinador",
        "Sí (TOTP)",
        f"Programas: {PROGRAMA_DEMO}",
        "Publica convocatorias, verifica documentos, conforma comité, asigna/evalúa coordinación, emite ofertas, suspende/reactiva/revoca y responde consultas.",
    ),
    (
        "finanzas.demo@ascenso.test",
        "AdministradorFinanciero",
        "Sí (TOTP)",
        "Todos los programas",
        "Registra donantes/aportes, programa desembolsos, confirma pagos con OTP, reportes financieros y exportación para auditoría.",
    ),
    (
        "evaluador1.demo@ascenso.test",
        "MiembroDelComite (interno)",
        "Sí (TOTP)",
        f"Programas: {PROGRAMA_DEMO}",
        "Declara conflicto y registra evaluaciones asignadas; recibe avisos y recordatorios del comité.",
    ),
    (
        "evaluador2.demo@ascenso.test",
        "MiembroDelComite (externo)",
        "Sí (TOTP)",
        f"Comités de: {PROGRAMA_DEMO} · institución Universidad Demo",
        "Evaluador externo limitado a los comités de sus programas; útil para conflictos y reasignaciones.",
    ),
    (
        "postulante.demo@ascenso.test",
        "Postulante",
        "No",
        "Cuenta propia · perfil V-26111222 (Postulante Demo)",
        "Registra perfil, consulta convocatorias, crea/envía postulaciones, carga documentos, subsana, consulta estado, retira y pregunta.",
    ),
    (
        "becario.demo@ascenso.test",
        "Becario",
        "No",
        f"Cuenta propia · roles Postulante + Becario · becarioId beca4100-0000-4000-8000-000000000001",
        "Consulta Mi beca, datos de pago, calendario, reportes académicos, pausas, renovaciones, línea de tiempo, privacidad y notificaciones.",
    ),
]


# ---------------------------------------------------------------------------
# Lectura y parseo de fuentes
# ---------------------------------------------------------------------------
def parsear_hus(texto: str) -> list[dict]:
    marcas = list(re.finditer(r"(?m)^## (HU-\d{2}): (.+?)\s*$", texto))
    if not marcas:
        raise ValueError("No se encontraron historias HU en el documento de historias.")
    hus: list[dict] = []
    for i, marca in enumerate(marcas):
        hid = marca.group(1)
        titulo = marca.group(2).strip()
        fin = marcas[i + 1].start() if i + 1 < len(marcas) else len(texto)
        cuerpo = texto[marca.end():fin]

        def campo(nombre: str) -> str:
            m = re.search(rf"(?m)^- \*\*{re.escape(nombre)}:\*\*\s*(.+?)\s*$", cuerpo)
            return m.group(1).strip() if m else ""

        rf = campo("RF")
        prioridad = campo("Prioridad")
        m_pri = re.search(r"\s*[·•]\s*Prioridad:\s*(.+?)\s*$", rf)
        if m_pri:
            prioridad = m_pri.group(1).strip()
            rf = rf[: m_pri.start()].strip()
        actor = campo("Actor principal")
        reglas = campo("Reglas")
        precondiciones = campo("Precondiciones")

        m_flujo = re.search(
            r"(?ms)^(?:###\s+)?Flujo principal[^\n]*\n(.*?)(?=^\s*(?:###\s+Flujos alternos|\*\*Postcondiciones|### Criterios de aceptación|Flujo principal\s*\())",
            cuerpo,
        )
        flujo = m_flujo.group(1).strip() if m_flujo else ""
        if not flujo:
            # Algunas HU numeran el flujo principal sin encabezado Markdown.
            m_flujo2 = re.search(r"(?ms)^Flujo principal[^\n]*\n(.*?)(?=^\s*(?:###\s+Flujos alternos|\*\*Postcondiciones|### Criterios de aceptación))", cuerpo)
            if m_flujo2:
                flujo = m_flujo2.group(1).strip()

        cas = re.findall(r"(?m)^- (CA-\d+\.\d+ .+?)\s*$", cuerpo)
        bitacora = ""
        m_bit = re.search(r"(?m)^\*\*Bit[áa]cora:\*\*\s*(.+)$", cuerpo)
        if m_bit:
            bitacora = m_bit.group(1).strip()
        notificacion = ""
        m_not = re.search(r"(?m)^\*\*Notificaci[óo]n:\*\*\s*(.+)$", cuerpo)
        if m_not:
            notificacion = m_not.group(1).strip()

        hus.append(
            {
                "id": hid,
                "titulo": titulo,
                "rf": rf,
                "prioridad": prioridad,
                "actor": actor,
                "reglas": reglas,
                "precondiciones": precondiciones,
                "flujo": flujo,
                "cas": cas,
                "bitacora": bitacora,
                "notificacion": notificacion,
                "cuerpo": cuerpo,
            }
        )
    return hus


def normalizar_ruta(ruta: str) -> str:
    ruta = re.sub(r"\{[^}]+\}", "{x}", ruta)
    ruta = re.sub(r"/:[^/\s]+", "/{x}", ruta)
    return ruta.strip().rstrip("/")


def extraer_rutas_matriz(texto: str) -> set[str]:
    rutas = set()
    for m in re.finditer(r"`([^`]+)`", texto):
        token = m.group(1).strip()
        token = re.sub(r"^(?:GET|POST|PUT|DELETE|PATCH)\s+", "", token).strip()
        if not token.startswith("/"):
            continue
        ruta = token.split()[0].strip("`.,;")
        if ruta.startswith("/"):
            rutas.add(normalizar_ruta(ruta))
    for m in re.finditer(r"(?:\bGET\b|\bPOST\b|\bPUT\b|\bDELETE\b|\bPATCH\b)\s+(/[^\s|`]+)", texto):
        rutas.add(normalizar_ruta(m.group(1).strip("`.,;")))
    return rutas


# ---------------------------------------------------------------------------
# Certificación 80 HU: datos específicos de la demo, rutas reales y usuarios
# ---------------------------------------------------------------------------
# Cada entrada: id -> (ruta, usuario, acción, qué debe pasar, nota/evidencia)
CERTIFICACION: dict[str, tuple[str, str, str, str, str]] = {
    "HU-01": (
        "/perfil (GET/POST/PUT) · /universidades · /universidades/{id}/carreras",
        "postulante.demo@ascenso.test",
        "Completar Mi perfil con identificación V-26111222, Universidad Aliada Demo, Ingeniería Informática, 2026-2 y datos socioeconómicos; guardar y reabrir.",
        "Perfil registrado y habilitado para postular; valida campos mínimos, ingreso ≥ 0, integrantes ≥ 1 e identificación única V-26111222; solo evaluadores/decisores autorizados ven datos socioeconómicos; evento PerfilDePostulanteRegistrado.",
        "Semilla: perfil de postulante.demo con V-26111222; Postulaciones__UsarAdaptadoresSimulados=false; probar confidencialidad con otro rol y copia del perfil al enviar (CA-01.6).",
    ),
    "HU-02": (
        "GET /ciclos/{cicloId}/verificacion-doble-beneficio · POST /ciclos/{cicloId}/postulaciones",
        "postulante.demo@ascenso.test / becario.demo@ascenso.test",
        "Consultar doble beneficio del ciclo 2026-2 con ambas cuentas demo. Para probar POST, publicar un ciclo de otro programa sin acumulación del mismo periodo, en el que ninguna cuenta tenga una postulación previa.",
        "Sin beca vigente permite continuar; con beca vigente en el mismo periodo sin acumulación bloquea y muestra motivo; dos coberturas completas bloquea aunque permita acumulación; Suspendida cuenta y Concluida/Revocada no; evento PostulacionBloqueadaPorDobleBeneficio.",
        "Demo nueva: Postulaciones__UsarAdaptadoresSimulados=false; programa sin acumulación, cobertura Parcial 80%; becario.demo V-20000001 con beca Activa en historial de Programas. Otros estados/regla B requieren escenarios adicionales.",
    ),
    "HU-03": (
        "GET /programas/{programaId}/nuevo-ciclo · GET /programas/{programaId}/nuevo-ciclo/periodos · POST /programas/{programaId}/ciclos · PUT /ciclos/{cicloId}",
        "coordinador.demo@ascenso.test (2FA)",
        "En Beca Ascenso Demo 2026 (Vigente), abrir Nuevo ciclo, verificar periodos 2026-2/2027-1 y publicar o editar un ciclo Programado con fechas, cupo ≤ disponible y documentos obligatorios.",
        "Ciclo Programado o Abierto según apertura; rechaza fechas incoherentes, cupo mayor al disponible, falta de obligatorios, ventana superpuesta o programa no vigente; solo el coordinador responsable; registra CicloDePostulacionPublicado.",
        "Semilla: ciclo en curso 123d0000-0000-4000-8000-000000000200 (2026-2, Abierto con 10 días de apertura y cierre +20); ciclo consolidado ...000201 (2025-2); no modificar el ciclo Abierto.",
    ),
    "HU-04": (
        "GET /convocatorias · GET /convocatorias/{id} (público, AllowAnonymous)",
        "postulante.demo@ascenso.test / sin sesión",
        "Consultar Convocatorias sin iniciar sesión y abrir el detalle del ciclo Abierto 2026-2 de Beca Ascenso Demo 2026.",
        "Solo aparecen ciclos Abiertos ordenados por cierre; detalle con cobertura, periodo, universidades/carreras, cupo, cierre, subsanación y documentos; indicador de elegibilidad para Ingeniería Informática; si no hay abiertos muestra Programadas.",
        "Rutas públicas sin datos personales; semilla: convocatoria del programa 8a2c5d10-3b4e-4f61-8c70-00000000c0a1 en 2026-2.",
    ),
    "HU-05": (
        "POST /ciclos/{cicloId}/postulaciones · POST /postulaciones/{id}/envio · GET /mis-postulaciones",
        "postulante.demo@ascenso.test",
        "Con la postulación semilla 300 EnPreparacion (o una nueva del ciclo 2026-2), cargar los obligatorios y enviar dentro de la ventana; probar documento faltante y doble envío.",
        "Pasa a Recibida con fecha/hora del servidor y número POS-2026-…; documento obligatorio faltante bloquea; opcionales no bloquean; una sola postulación por ciclo; fuera de ventana rechaza; notifica al postulante.",
        "Semilla: postulación 123d0000-0000-4000-8000-000000000300 EnPreparacion; POS-2026-000001 (301) Recibida; POS-2026-000002 (302) EnVerificacion.",
    ),
    "HU-06": (
        "GET /postulaciones/{id}/documentos · POST /postulaciones/{id}/documentos/{tipo}",
        "postulante.demo@ascenso.test",
        "En la postulación en preparación subir PDF de ConstanciaAcademica e Identificacion; intentar un .docx y un archivo mayor al límite; reemplazar un documento.",
        "Documento queda Cargado en Firebase asociado a la postulación y tipo; acepta PDF/JPG/PNG dentro del tamaño; conserva versión anterior; actualiza avance de obligatorios; acceso de otro postulante denegado.",
        "Semilla: ConstanciaAcademica e Identificacion obligatorios; Referencia opcional; la 300 inicia SinCargar. Firebase real es necesario para acreditar persistencia; memoria local solo prueba el flujo.",
    ),
    "HU-07": (
        "Job Hangfire abrir-y-cerrar-ciclos · POST /ciclos/{cicloId}/cierre/reprocesar · GET /ciclos/{id}/verificacion",
        "Sistema (Hangfire) / coordinador.demo@ascenso.test",
        "Al vencer la ventana del ciclo 2026-2, ejecutar o reprocesar el cierre del ciclo y revisar la bandeja de verificación y las notificaciones.",
        "Ciclo Cerrado; postulaciones Recibidas pasan a EnVerificacion con un solo evento PostulacionEnVerificacion y una sola notificación aunque se reprocese; Retiradas intactas; no enviadas quedan fuera; coordinador recibe resumen.",
        "Job real abrir-y-cerrar-ciclos; reprocesar es M2M con azp autorizado; semilla ciclo 123d0000-0000-4000-8000-000000000200.",
    ),
    "HU-08": (
        "GET /ciclos/{id}/verificacion · GET /postulaciones/{id}/verificacion · POST /postulaciones/{id}/documentos/{tipo}/versiones/{n}/aprobacion · POST .../rechazo",
        "coordinador.demo@ascenso.test (2FA)",
        "Abrir la bandeja En verificación del ciclo 2026-2, revisar la postulación semilla 302 (POS-2026-000002) y aprobar un documento y rechazar otro con motivo.",
        "Documento Aprobado o Rechazado con quién/cuándo; rechazo exige motivo no vacío y notifica al postulante con fecha límite; fuera de plazo o estado distinto rechaza; MiembroDelComite recibe 403.",
        "Semilla: POS-2026-000002 con documentos mixtos; POS-2026-000004 NoElegible por documentación incompleta; no verificar fuera de EnVerificacion.",
    ),
    "HU-09": (
        "POST /postulaciones/{id}/documentos/{tipo}/subsanacion",
        "postulante.demo@ascenso.test",
        "Sobre la postulación con documento rechazado, abrir el aviso, ver motivo y fecha límite, y reemplazar la constancia por un PDF válido.",
        "Nueva versión Cargado y versión rechazada conservada con su motivo; solo en plazo y sobre documento Rechazado; notifica al coordinador; fuera de plazo o documento Aprobado bloquea; evento DocumentoReemplazado.",
        "Usar un expediente propio llevado a EnVerificacion y rechazado por el coordinador; la 302 semilla pertenece a una cuenta sintética. Respetar fecha límite de subsanación.",
    ),
    "HU-10": (
        "Job Hangfire resolver-completitud-vencida · GET /mis-postulaciones/{id}",
        "Sistema (Hangfire) / postulante.demo@ascenso.test",
        "Al vencer la fecha límite de subsanación del ciclo, ejecutar el job de completitud documental y consultar las postulaciones del ciclo.",
        "Con obligatorios aprobados pasa a EnEvaluacion; con obligatorio rechazado sin reemplazo pasa a NoElegible con motivo 'Documentación incompleta' y documento; opcional rechazado no bloquea; nunca salta desde Recibida.",
        "Job real resolver-completitud-vencida; semilla POS-2026-000004 NoElegible (304) y POS-2026-000005 EnEvaluacion (305).",
    ),
    "HU-11": (
        "POST /postulaciones/{id}/anulacion-no-elegible",
        "coordinador.demo@ascenso.test (2FA)",
        "Abrir la postulación NoElegible semilla 304 (POS-2026-000004) y anular el resultado con justificación, probando destino Admitir a evaluación o Reabrir subsanación.",
        "Pasa a EnEvaluacion o EnVerificacion según destino; justificación obligatoria; registra ResultadoNoElegibleAnulado con actor, fecha, justificación y estados; bloquea si el ranking ya fue emitido; bitácora inmutable.",
        "Semilla POS-2026-000004 con motivo 'Documentación incompleta' y faltante ConstanciaAcademica; no anular si el ranking del ciclo ya está emitido.",
    ),
    "HU-12": (
        "GET /mis-postulaciones · GET /mis-postulaciones/{id}",
        "postulante.demo@ascenso.test",
        "Consultar Mis postulaciones y abrir el detalle del expediente propio 300 después de enviarlo, o de otro expediente propio llevado al estado requerido. Probar un identificador ajeno.",
        "Lista estado actual y último cambio; detalle con secuencia de etapas, fechas y documentos; documento rechazado muestra motivo y fecha límite; no expone puntuaciones, comentarios ni evaluadores; acceso a postulación ajena denegado.",
        "Semilla 300 pertenece a postulante.demo; 301/302/304 son de cuentas sintéticas. Verificar que el postulante no vea expedientes ajenos ni evaluaciones.",
    ),
    "HU-13": (
        "POST /mis-postulaciones/{id}/retiro",
        "postulante.demo@ascenso.test",
        "Sobre una postulación propia Recibida o EnVerificacion (usar una de prueba), ejecutar Retirar postulación con confirmación y motivo opcional.",
        "Cambia a Retirada una sola vez e irreversiblemente, con evento PostulacionRetirada y notificaciones; bloqueado en EnEvaluacion; concurrencia no pisa la transición; aparece en historial y reportes.",
        "No retirar la postulación que se usará en el flujo E2E; crear y enviar otro expediente propio de prueba. 301/302 no pertenecen a postulante.demo.",
    ),
    "HU-14": (
        "GET/POST /api/evaluacion/programas/{programaId}/comite · /comite/miembros · POST /comite/miembros/{usuarioId}/desactivacion · PUT /comite/jefatura · GET /comite/candidatos",
        "coordinador.demo@ascenso.test (2FA)",
        "En Beca Ascenso Demo 2026, abrir Comité evaluador, buscar candidatos, agregar/desactivar miembros y designar jefatura usando evaluador1.demo y evaluador2.demo semilla.",
        "Miembros activos notificados; advertencia si hay menos de dos; una sola jefatura; desactivar anula evaluaciones Asignadas y conserva Enviadas; coordinador de otro programa recibe 403.",
        "Semilla: evaluador1.demo interno y evaluador2.demo externo (Universidad Demo) en programa 8a2c5d10-3b4e-4f61-8c70-00000000c0a1.",
    ),
    "HU-15": (
        "GET/PUT /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/rubrica · GET .../rubrica/ciclo-anterior",
        "coordinador.demo@ascenso.test (2FA)",
        "Abrir Rúbrica de evaluación del ciclo 2026-2, copiar/guardar tres criterios con pesos 40/35/25 y rango 0–10, umbral de discrepancia 20 y puntaje mínimo de aprobación 60.",
        "Rúbrica Vigente si suma exactamente 100, pesos > 0 y máximo > mínimo; rechaza suma 95 o rango invertido; se congela con la primera asignación y ya no cambia; AdministradorFinanciero recibe 403.",
        "Semilla: Rendimiento académico 40, Situación socioeconómica 35, Participación y compromiso 25; umbral 20; mínimo 60.",
    ),
    "HU-16": (
        "GET/POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/asignaciones · GET .../evaluadores-disponibles · GET .../evaluaciones/requieren-reasignacion",
        "coordinador.demo@ascenso.test (2FA)",
        "Listar postulaciones EnEvaluacion (semilla 303 y 305), fijar fecha límite de revisión y asignar evaluador1/evaluador2 sin conflicto.",
        "Crea evaluación Asignada por par postulación-evaluador; exige al menos dos evaluaciones válidas salvo excepción justificada; excluye miembros con conflicto; congela rúbrica; notifica asignaciones y muestra bandeja de reasignación.",
        "Semilla: 303 (evaluacionDiscrepancia) con dos evaluaciones Enviadas 9.0 vs 5.0; 305 (evaluacionPendiente) con evaluador1 Enviada 8.0 y evaluador2 Asignada.",
    ),
    "HU-17": (
        "GET /api/evaluacion/mis-evaluaciones · POST /api/evaluacion/mis-evaluaciones/{evaluacionId}/declaracion-sin-conflicto · POST .../declaracion-de-conflicto",
        "evaluador1.demo@ascenso.test (2FA) / evaluador2.demo@ascenso.test (2FA)",
        "Abrir la bandeja de evaluaciones y declarar sin conflicto en una asignación; luego declarar conflicto en otra para observar anulación y alerta al coordinador.",
        "Sin declaración no ve expediente ni rúbrica; sin conflicto registra fecha/hora y habilita; con conflicto la evaluación queda Anulada, sale de bandeja y se notifica reasignación; declaración inmutable en bitácora.",
        "Conflicto semilla recomendado: evaluador2 sobre la evaluación Asignada de la postulación 305; no usar la evaluación que se requiere para E2E si se necesita completa.",
    ),
    "HU-18": (
        "GET /api/evaluacion/mis-evaluaciones/{evaluacionId} · GET .../expediente · PUT .../borrador · POST .../envio · GET .../puntuaciones-del-comite",
        "evaluador1.demo@ascenso.test (2FA) / evaluador2.demo@ascenso.test (2FA)",
        "Abrir una evaluación asignada, completar todos los criterios con notas y comentarios, guardar borrador y enviar confirmando que no se podrá modificar.",
        "Puntaje calculado con pesos 40/35/25 (p. ej. 8, 6, 10 → 76.00); exige todos los criterios, rango y comentario; evaluación Enviada inmutable; ciego entre evaluadores hasta cerrar revisión; concurrencia no sobrescribe.",
        "Semilla: evaluador1 9.0 y evaluador2 5.0 en 303; evaluador1 8.0 y evaluador2 Asignada en 305.",
    ),
    "HU-19": (
        "GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/revision · POST .../revision/cierre",
        "coordinador.demo@ascenso.test (2FA)",
        "Abrir Avance de revisión del ciclo 2026-2, completar evaluaciones pendientes y cerrar el periodo de revisión.",
        "Bloquea si hay evaluaciones Asignadas o EnBorrador o faltan mínimas Enviadas; al cerrar notifica evaluadores, habilita puntuaciones cruzadas solo de lo evaluado y rechaza nuevos envíos; antes del cierre el coordinador no ve puntajes.",
        "Semilla: en 305 falta la evaluación de evaluador2; en 303 la discrepancia 9.0/5.0 debe resolverse antes de emitir.",
    ),
    "HU-20": (
        "POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/consolidacion · POST .../ranking/emision · GET .../ranking · GET /api/evaluacion/ciclos/{ciclo}/ranking/emitido",
        "coordinador.demo@ascenso.test (2FA) / ServicioInterno M2M para ranking emitido",
        "Consolidar evaluaciones del ciclo consolidado 2025-2 (o del ciclo en curso con casos resueltos), revisar ranking Preliminar y emitir con vigencia de lista de espera.",
        "Consolidado = promedio de evaluaciones Enviadas sin Anuladas; orden descendente; corte por cupo y presupuesto; bloquea si hay discrepancia o caso límite sin resolver; bajo puntaje mínimo pasa a Rechazada; Emitido inmutable y notificado.",
        "Semilla ciclo consolidado 123d0000-0000-4000-8000-000000000201: notas 9.0, 8.0, 7.0, 5.0; cupo 1; presupuesto 50,000; umbral 20; mínimo 60.",
    ),
    "HU-21": (
        "GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/postulaciones/{postulacionId}/discrepancia",
        "coordinador.demo@ascenso.test (2FA) / Sistema al consolidar",
        "Consolidar el ciclo en curso y abrir la discrepancia de la postulación semilla 303 (evaluaciones 9.0 vs 5.0, diferencia mayor al umbral 20).",
        "Marca EnDiscrepancia con diferencia 40 sobre 100; el estado de la postulación sigue EnEvaluacion; diferencia igual al umbral no marca; con tres evaluaciones usa máximo-mínimo; notifica al coordinador.",
        "Semilla: 303 con evaluador1 9.0 (90) y evaluador2 5.0 (50) → discrepancia 40 > umbral 20; DiscrepanciaDetectada en bitácora.",
    ),
    "HU-22": (
        "POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/postulaciones/{postulacionId}/evaluaciones-adicionales · POST .../confirmacion-puntaje",
        "coordinador.demo@ascenso.test (2FA) / evaluador adicional (2FA)",
        "Sobre la postulación 303 EnDiscrepancia, pedir una evaluación adicional a un tercer miembro o confirmar el puntaje consolidado con justificación.",
        "Evaluación adicional asignada y ciega; al enviarse recalcula el promedio y quita la marca; confirmación justificada quita la marca sin cambiar consolidado; sin justificación no guarda; evaluaciones Enviadas no se modifican ni descartan.",
        "Con los dos evaluadores semilla, usar confirmación justificada o agregar un miembro adicional con HU-14; CA-22.1/CA-22.2.",
    ),
    "HU-23": (
        "GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/ranking/casos-limite/{casoLimiteId} · POST .../resolucion",
        "coordinador.demo@ascenso.test (2FA) / jefatura del comité (2FA)",
        "Abrir un caso límite de empate o presupuesto insuficiente en el ranking Preliminar, seleccionar exactamente N postulaciones con justificación y resolver.",
        "Respeta cupo y presupuesto; justificación obligatoria; seleccionadas quedan dentro del corte y las demás encabezan la lista de espera; solo Coordinador o Jefatura habilitada; bitácora registra decisor, rol y justificaciones.",
        "Semilla ciclo consolidado 201 con cupo 1 y presupuesto 50,000; crear empate/caso con postulaciones de prueba sin alterar la semilla.",
    ),
    "HU-24": (
        "GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/lista-de-espera · POST /api/evaluacion/integracion/eventos/cupo-liberado · POST .../oferta-emitida",
        "coordinador.demo@ascenso.test (2FA) / Integración M2M",
        "Tras emitir el ranking del ciclo consolidado 201, consultar la lista de espera y simular una liberación de cupo/presupuesto (rechazo, expiración o revocación) para ver la propuesta.",
        "Entradas bajo la línea de corte y sobre el puntaje mínimo en orden, estado EnEvaluacion; propone la primera que cabe en el presupuesto liberado sin autoasignar; al emitir oferta sale de la lista y notifica.",
        "Semilla ciclo 201: 4 postulaciones consolidadas, cupo 1, vigencia lista 30 días; usar junto con HU-25 y E2E-02.",
    ),
    "HU-25": (
        "Job Hangfire evaluacion-cerrar-listas-espera-vencidas · GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/lista-de-espera",
        "Sistema (Hangfire) / coordinador.demo@ascenso.test",
        "Al vencer la vigencia de la lista de espera, ejecutar el job de cierre y revisar las postulaciones del ciclo consolidado 201.",
        "Lista cerrada; entradas pasan a Rechazada con motivo 'No otorgada por falta de cupo o presupuesto' y notificación; Otorgadas quedan intactas; no hay nuevos llamados; ninguna queda EnEvaluacion.",
        "Job real evaluacion-cerrar-listas-espera-vencidas; no consumir la semilla del ciclo 201 si aún se usará para HU-24/E2E-02.",
    ),
    "HU-26": (
        "POST /api/programas · PUT /api/programas/{id}",
        "direccion.demo@ascenso.test (2FA)",
        "Revisar Beca Ascenso Demo 2026 o registrar un programa de prueba con cobertura, cupo, duración, donantes/aportes y coordinador responsable.",
        "Queda EnConfiguracion con presupuesto derivado de aportes > 0; valida nombre único, porcentaje 1–99 o monto fijo > 0, cupo/duración > 0 y al menos un aporte; notifica al coordinador; un no Direccion recibe 403.",
        "Semilla: Beca Ascenso Demo 2026 · parcial 80% · cupo 10 · 4 periodos · aporte 50,000 · donante Fundación Demo Ascenso (J-12345678-9).",
    ),
    "HU-27": (
        "GET/PUT /api/programas/{id}/configuracion · GET /api/programas/{id}/universidades-elegibles · POST /api/programas/{id}/configuracion/enviar",
        "coordinador.demo@ascenso.test (2FA)",
        "Abrir Configuración de Beca Ascenso Demo 2026, verificar Universidad Aliada Demo/Ingeniería Informática, condiciones de permanencia, renovación y plazos; enviar a aprobación si está EnConfiguracion.",
        "Solo convenios vigentes y carreras del convenio; exige al menos una universidad con carrera, una condición con consecuencia y plazos positivos; pasa a Pendiente de aprobación y notifica a Dirección; coordinador ajeno 403.",
        "Semilla: promedio mínimo 12, renovación 14, ventana 30 días, plazos 10/15/30/10/5 días, exige compromiso; programa 8a2c5d10-3b4e-4f61-8c70-00000000c0a1 ya Vigente.",
    ),
    "HU-28": (
        "GET /api/programas/pendientes-de-aprobacion · GET /api/programas/{id}/resumen-de-revision · POST /api/programas/{id}/aprobacion · POST /api/programas/{id}/devolucion",
        "direccion.demo@ascenso.test (2FA)",
        "En un programa Pendiente de aprobación, abrir Resumen de revisión y aprobar; probar devolución con observación obligatoria.",
        "Aprobar cambia a Vigente y notifica al coordinador; devolución exige observación y vuelve a EnConfiguracion; no se publican ciclos antes; Coordinador no puede aprobar su propio programa.",
        "Semilla Beca Ascenso Demo 2026 ya Vigente; registrar un programa nuevo con HU-26/27 para probar aprobación/devolución.",
    ),
    "HU-29": (
        "GET/POST /api/programas/donantes · GET/POST /api/programas/{programaId}/aportes · POST /api/programas/{programaId}/aportes/{aporteId}/ajustes · GET /api/programas/aportes",
        "finanzas.demo@ascenso.test (2FA)",
        "Consultar donante Fundación Demo Ascenso (J-12345678-9) y aporte semilla de 50,000; registrar un aporte o ajuste de prueba en Beca Ascenso Demo 2026.",
        "Donante único por identificación; aporte > 0 suma al presupuesto total y disponible; ajuste no deja saldo negativo; aportes inmutables; Coordinador recibe 403.",
        "Semilla: Fundación Demo Ascenso, RIF J-12345678-9, aporte 50,000, referencia 'Acuerdo Demo Área 3 2026'; preservar el aporte semilla.",
    ),
    "HU-30": (
        "GET/POST /api/programas/universidades · POST /api/programas/universidades/{id}/convenios · POST /api/programas/universidades/{id}/carreras · POST /api/programas/universidades/{id}/costos",
        "direccion.demo@ascenso.test (2FA)",
        "Revisar Universidad Aliada Demo (J-87654321-0), su convenio vigente y carrera Ingeniería Informática; registrar/renovar un convenio de prueba o una universidad nueva.",
        "Identificación única, fin > inicio, al menos una carrera y costos > 0; documento del convenio en Firebase; disponible para perfiles y programas; al vencer pasa a Vencido y notifica a Dirección y coordinadores.",
        "Semilla: Universidad Aliada Demo, RIF J-87654321-0, convenio -30/+365 días, Ingeniería Informática, costo 1200, datos bancarios cifrados.",
    ),
    "HU-31": (
        "GET /api/programas/universidades/{id}/costos · POST /api/programas/universidades/{id}/costos · PUT /api/programas/universidades/{id}/costos/{carreraId}/{periodoId}",
        "direccion.demo@ascenso.test (2FA)",
        "Abrir Costos de matrícula de referencia de Universidad Aliada Demo y registrar el costo de Ingeniería Informática para 2027-1 o corregir un costo no usado.",
        "Historial conserva 2026-2 en 1,200 y agrega el periodo nuevo; ofertas y renovaciones usan la tarifa del periodo; no edita costo ya usado en oferta; alerta a Dirección si falta costo al emitir.",
        "Semilla: costo 1,200 para Ingeniería Informática en 2026-2; periodo Futuro 2027-1 (67de0000-0000-4000-8000-000000000002) disponible.",
    ),
    "HU-32": (
        "GET /api/programas/presupuesto · GET /api/programas/{id}/presupuesto · GET /api/programas/{id}/reservas",
        "finanzas.demo@ascenso.test (2FA) / coordinador.demo@ascenso.test (2FA)",
        "Consultar Presupuesto de programas y el detalle de Beca Ascenso Demo 2026; verificar desglose de comprometido, aportes y cupo disponible.",
        "Muestra total, comprometido, desembolsado y disponible; cupo disponible = cupo - ofertas vigentes - becas; renovaciones pendientes cuentan; se actualiza en vivo; Coordinador solo ve sus programas.",
        "Semilla: total 50,000; proyección reportería comprometido 7,680, desembolsado 200, disponible 42,120; cupo del programa 10.",
    ),
    "HU-33": (
        "POST /api/programas/{id}/reservas · POST /api/programas/{id}/reservas/{origenId}/liberacion · PUT /api/programas/{id}/reservas/{reservaId}/vinculo-beca · GET /api/programas/{id}/reservas/operaciones/{operacionId}",
        "Sistema (invocado por oferta/renovación) / Integración M2M",
        "Verificar la reserva de presupuesto y cupo al emitir oferta o renovar; probar monto excesivo, sin cupo y liberación al expirar, rechazar o revocar.",
        "Reserva atómica: descuenta disponible y cupo; rechaza si excede el disponible o no hay cupo; liberación devuelve monto y cupo una sola vez; disponible nunca negativo; eventos PresupuestoReservado/ReservaDePresupuestoRechazada/PresupuestoLiberado.",
        "Semilla: reservas de oferta emitida 123d…0521 y beca activa 123d…0531; preservar los IDs 45de para Áreas 4 y 5.",
    ),
    "HU-34": (
        "GET /api/programas/{id}/postulaciones-seleccionadas · POST /api/programas/{id}/ofertas · GET /api/programas/ofertas/{id} · GET /api/programas/ofertas/{id}/carta",
        "coordinador.demo@ascenso.test (2FA) / postulante.demo@ascenso.test para ver oferta",
        "Abrir Postulaciones seleccionadas de Beca Ascenso Demo 2026, emitir oferta a una seleccionada y descargar la carta de otorgamiento.",
        "Revalida doble beneficio y reserva presupuesto/cupo; oferta Emitida con monto por periodo (80% sobre costo vigente), duración 4, condiciones y fecha límite; postulación Otorgada; carta en Firebase; todo o nada.",
        "Semilla: oferta emitida 123d…0520 y oferta aceptada 123d…0530; montoPorPeriodo semilla 960; costo referencia 1,200.",
    ),
    "HU-35": (
        "GET /api/programas/ofertas/{id} · POST /api/programas/ofertas/{id}/aceptacion · POST /api/programas/ofertas/{id}/rechazo",
        "postulante.demo@ascenso.test / becario.demo@ascenso.test",
        "Abrir una oferta emitida de prueba, revisar carta/monto/condiciones y aceptar antes de la fecha límite; probar rechazo en otra oferta para ver la liberación.",
        "Aceptar: oferta Aceptada y beca Otorgada; si no exige compromiso pasa a Activa con BecaOtorgada→BecaActivada; con compromiso queda Otorgada/Pendiente; rechazar libera reserva y propone lista de espera; fuera de plazo rechaza.",
        "Semilla programa exigeCompromiso=true y oferta aceptada 123d…0530 con beca 123d…0533; usar oferta nueva para no alterar la semilla.",
    ),
    "HU-36": (
        "Job Hangfire programas-expirar-ofertas · GET /api/programas/ofertas/{id}",
        "Sistema (Hangfire) / coordinador.demo@ascenso.test",
        "Con una oferta Emitida cuya fecha límite venció (prueba aislada o controlada), ejecutar el job de expiración y consultar oferta, presupuesto y lista de espera.",
        "Oferta Expirada (no Rechazada), reserva de presupuesto/cupo liberada una sola vez, notificación al postulante y propuesta al coordinador del siguiente en lista de espera; sin duplicados si corre dos veces.",
        "Job real programas-expirar-ofertas; la oferta semilla 123d…0520 es para HU-34/35, no dejarla expirar sin control.",
    ),
    "HU-37": (
        "GET /api/programas/becas/{becaId}/compromiso · GET .../documento · POST .../versiones",
        "becario.demo@ascenso.test",
        "Entrar a Mi beca, descargar el compromiso del programa y cargar un PDF firmado de prueba para una beca Otorgada con compromiso Pendiente o Rechazado.",
        "Compromiso pasa a EnRevision con archivo en Firebase y conserva la versión rechazada; bloquea programar desembolsos mientras no esté Aprobado; programa sin compromiso no muestra la carga; notifica al coordinador.",
        "Semilla Areas123: compromiso 123d…0535 EnRevision con versión cargada; para probar la carga usar una beca nueva de HU-35 con compromiso Pendiente.",
    ),
    "HU-38": (
        "GET /api/programas/compromisos/por-revisar · POST /api/programas/compromisos/{id}/aprobacion · POST .../rechazo",
        "coordinador.demo@ascenso.test (2FA)",
        "Abrir la bandeja Compromisos por revisar, revisar el compromiso semilla 123d…0535 y aprobar o rechazar con motivo.",
        "Aprobar deja compromiso Aprobado y beca Otorgada→Activa con BecaActivada; rechazo exige motivo y la beca sigue Otorgada; no se aprueba un compromiso Pendiente; notifica a becario y finanzas.",
        "Semilla: compromiso 123d…0535 EnRevision; al aprobar se habilita la programación de desembolsos de HU-42.",
    ),
    "HU-39": (
        "GET /api/programas/historial",
        "coordinador.demo@ascenso.test (2FA) / direccion.demo@ascenso.test (2FA) / finanzas.demo@ascenso.test (2FA)",
        "Consultar Historial de becas por persona (V-26111222 o V-20000001), por programa Beca Ascenso Demo 2026 y por periodo, y abrir el detalle.",
        "Lista cronológica de postulaciones y becas con estados, motivos, montos y cumplimiento; indica beca vigente y cobertura (insumo HU-02); alcance por programa; MiembroDelComite recibe 403.",
        "Semilla: becario.demo con becas 45de…0100 Activa y 45de…0200 Suspendida; postulaciones 123d…0300 a 0305.",
    ),
    "HU-40": (
        "GET/POST /api/desembolsos/mi-beca/datos-de-pago",
        "becario.demo@ascenso.test",
        "En Mi beca, consultar los datos de pago enmascarados y registrar datos para una beca Activa sin registro; verificar la cuenta semilla terminada en 4501.",
        "Guarda banco, tipo de cuenta, número y titular; valida formato y longitud (20 dígitos Banco Demo); muestra solo •••• 4501; un solo registro por beca y luego solo modificación con OTP; datos ocultos a otros roles.",
        "Semilla: Banco Demo, Corriente, cuenta •••• 4501, titular Becario Demo; número cifrado con claves de Desembolsos.",
    ),
    "HU-41": (
        "GET /api/desembolsos/mi-beca/datos-de-pago · POST .../modificacion/solicitud · POST .../modificacion/confirmacion · GET .../historial",
        "becario.demo@ascenso.test / finanzas.demo@ascenso.test (2FA)",
        "Solicitar modificación de datos de pago del becario semilla, recibir el OTP (sin mostrarlo en evidencias) y confirmar una cuenta nueva de prueba; consultar el historial.",
        "Envía OTP y valida vigencia/intentos; guarda nueva cuenta vigente conservando la anterior en historial; notifica al correo del becario; Finanzas puede modificar con su propio OTP; pagos posteriores usan los datos nuevos.",
        "Semilla actual termina en 4501; usar cuenta ficticia nueva y nunca capturar el código OTP ni secretos en la evidencia.",
    ),
    "HU-42": (
        "GET /api/desembolsos/becas-por-programar · POST /api/desembolsos/becas/{becaId}/calendario/propuesta · POST .../calendario · POST .../calendario/desembolsos",
        "finanzas.demo@ascenso.test (2FA)",
        "Abrir Becas por programar del periodo 2026-2, elegir modalidad Mensual, ajustar cuotas y confirmar el calendario para una beca Activa con compromiso Aprobado y datos de pago.",
        "Propone cuotas iguales dentro del periodo; suma ≤ monto aprobado; solo becas Activas/Renovadas con compromiso Aprobado y datos de pago; rechaza Suspendida, compromiso pendiente o suma excedida; notifica calendario al becario.",
        "Semilla: beca 45de…0100 con 6 cuotas (dos Pagadas, una Fallida, una Devuelta, dos Programadas); beca 45de…0200 Suspendida no se programa hasta reactivar.",
    ),
    "HU-43": (
        "GET /api/desembolsos/programados · GET /api/desembolsos/por-resolver · POST /api/desembolsos/{desembolsoId}/confirmacion/solicitud · POST .../confirmacion",
        "finanzas.demo@ascenso.test (2FA)",
        "Abrir desembolsos Programados (filtrar por fecha/programa), iniciar la confirmación de un pago semilla, ingresar fecha/monto/referencia/destinatario, pedir OTP y confirmar.",
        "Valida datos, fecha no futura, monto ≤ programado, beca Activa/Renovada y OTP; desembolso queda Pagado; comprometido baja y desembolsado sube; pago parcial crea Pagado + Programado nuevo; doble confirmación solo una; notifica al becario.",
        "Semilla cuotas 5 (día 0) y 6 (+30) Programadas de 100 USD; al confirmar se referencia DEMO-5/DEMO-6; el OTP no se registra en la evidencia.",
    ),
    "HU-44": (
        "POST /api/desembolsos/{desembolsoId}/falla · POST .../devolucion · POST .../reprogramacion",
        "finanzas.demo@ascenso.test (2FA)",
        "Registrar una falla sobre un Programado, una devolución sobre un Pagado y reprogramar una devolución de prueba; revisar la cuota semilla Fallido (DEMO-3) y Devuelto (DEMO-4).",
        "Falla deja Fallido sin mover desembolsado; devolución deja Devuelto, baja desembolsado y sube comprometido; reprogramación crea nuevo Programado referenciando el original sin revertir Devuelto; beca revocada cancela y libera; Fallido no vuelve a Pagado.",
        "Semilla: cuota 3 Fallido (Transferencia rechazada) y cuota 4 Devuelto 100 USD (DEV-DEMO); preservar la semilla si se usa en HU-50.",
    ),
    "HU-45": (
        "POST /api/seguimiento/becas/{becaId}/suspender · POST /api/seguimiento/becas/{becaId}/suspension/posponer-revision",
        "coordinador.demo@ascenso.test (2FA)",
        "Sobre una beca Activa de prueba (o la beca semilla 45de…0100 si no se usa en otros flujos), elegir Suspender beca con tipo, motivo, acción esperada y fecha de revisión futura o indefinida.",
        "Beca Activa→Suspendida, suspensión Vigente y desembolsos Programados→Detenidos; comprometido no cambia; exige motivo/acción y fecha o marca indefinida; rechaza desde Otorgada; notifica a becario y finanzas.",
        "Semilla: beca 45de…0200 ya Suspendida con revisión vencida y cuota 7 Detenida; usarla para HU-46/47 sin suspenderla de nuevo.",
    ),
    "HU-46": (
        "GET /api/desembolsos/alertas/revision-de-suspension · Job Hangfire diario de revisiones de suspensión",
        "coordinador.demo@ascenso.test (2FA) / Sistema (Hangfire)",
        "Abrir Revisiones de suspensión y localizar la beca semilla 45de…0200 con fecha de revisión vencida (ayer); confirmar la alerta con enlace a la beca.",
        "Alerta el día de revisión o después con becario, programa, motivo, días suspendida y enlace; indefinida nunca alerta; reactivada antes no alerta; repite y escala a Dirección a los 14 días; la beca sigue Suspendida hasta que alguien decida.",
        "Semilla: suspensión 45de0000-0000-4000-8000-000000000006, beca 45de…0200, motivo Revisión académica, acción Presentar constancia de matrícula, revisión vencida ayer.",
    ),
    "HU-47": (
        "POST /api/seguimiento/becas/{becaId}/reactivar · GET /api/seguimiento/becas/{becaId} (M2M) · GET /api/seguimiento/becas/{becaId}/compromiso",
        "coordinador.demo@ascenso.test (2FA)",
        "Abrir la beca suspendida 45de…0200 desde la alerta, verificar la constancia de matrícula vigente (origen Constancia, referencia DEMO-HU47-4501) y reactivar con justificación.",
        "Beca Suspendida→Activa, suspensión Resuelta y desembolsos Detenidos del periodo vigente→Programados; exige estatus académico verificado; rechaza Revocada/Concluida; registra BecaReactivada y DesembolsoReanudado; notifica a becario y finanzas.",
        "Semilla: constancia certificada del periodo 2026-2 con referencia DEMO-HU47-4501 (17/20, Inscrito); beca 45de0000-0000-4000-8000-000000000200; calendario 2026-2 Actual.",
    ),
    "HU-48": (
        "POST /api/seguimiento/becas/{becaId}/revocar/otp · POST /api/seguimiento/becas/{becaId}/revocar",
        "coordinador.demo@ascenso.test (2FA)",
        "Sobre una beca de prueba (no la semilla 45de…0200 que se usará en HU-47), abrir Revocar beca, revisar la situación financiera, indicar causa/motivo, solicitar OTP y confirmar.",
        "Pide OTP; con código válido beca→Revocada, desembolsos Programados/Detenidos→Cancelados, libera monto no desembolsado y cupo, resuelve suspensión y cierra compromiso si aplica; Pagados se conservan; propone siguiente en lista de espera; irreversible.",
        "Usar beca creada en E2E-01 o prueba aislada; no revocar las becas semilla 45de…0100/0200 durante la defensa si se necesitan en otros flujos.",
    ),
    "HU-49": (
        "GET /api/desembolsos/mi-beca/desembolsos",
        "becario.demo@ascenso.test",
        "Entrar a Mi beca › Desembolsos y consultar el periodo 2026-2; alternar a la beca Suspendida terminada en 200 para ver las cuotas Detenidas.",
        "Muestra monto aprobado, total pagado y pendiente; lista cada cuota con fecha, monto, destinatario, estado y referencia si Pagado; Devuelto indica motivo y acción; Suspendida muestra Detenidos; solicitud de beca ajena denegada.",
        "Semilla beca 45de…0100: dos Pagados 100, un Fallido, un Devuelto y dos Programados; beca 45de…0200: cuota 7 Detenida; cuenta •••• 4501.",
    ),
    "HU-50": (
        "POST /api/desembolsos/reportes/financiero · GET /api/desembolsos/reportes/financiero/{id} · GET /api/desembolsos/reportes/financiero/{id}/archivo",
        "finanzas.demo@ascenso.test (2FA) / direccion.demo@ascenso.test (2FA) / coordinador.demo@ascenso.test (2FA)",
        "En Reportes financieros, generar el estado financiero por programa y periodo 2026-2, revisar cifras y exportar CSV/PDF; probar un programa sin movimientos si aplica.",
        "Cifras coherentes: total, comprometido desglosado, desembolsado (pagados menos devueltos), disponible, becas por estado, liberados y pendientes; exportaciones sin nombres ni identificaciones; ReporteFinancieroExportado en bitácora; segundo plano avisa.",
        "Semilla reportería: total 50,000; comprometido 7,680; desembolsado 200; disponible 42,120; Suspendida cuenta comprometida y Devuelto no suma desembolsado.",
    ),
    "HU-51": (
        "GET /api/seguimiento/mi-beca/reportes/{periodo} · POST /api/seguimiento/mi-beca/reportes · PUT /api/seguimiento/mi-beca/reportes/{reporteId}",
        "becario.demo@ascenso.test",
        "En Mi beca › Reporte académico, entregar el reporte del periodo 2026-2 con promedio, materias aprobadas/reprobadas, estado de matrícula y constancias; probar entrega tardía.",
        "Reporte Recibido (o con marca Entrega tardía y alerta al coordinador); valida rango de escala, enteros no negativos, condiciones obligatorias del programa y formato; constancias en Firebase; dispara evaluación de permanencia.",
        "Semilla 2026-2: beca Activa 45de…0100 con riesgo reporteVencido=true; la beca Suspendida 0200 ya tiene reporte certificado por universidad.",
    ),
    "HU-52": (
        "PUT /internos/becas/{becaId}/periodos/{periodoId}/reporte-certificado · POST /internos/eventos",
        "API universidad aliada / token M2M Integración (sin rol humano)",
        "Invocar la integración con la Universidad Aliada Demo (Mock API) para certificar el reporte académico 2026-2 de una beca y verificar la normalización de escala/formato.",
        "Reporte Recibido con origen Universidad; adaptador convierte escala (p. ej. 8.4/10 → 16.8/20); prevalece sobre el reporte del becario y marca discrepancia; fallo de 3 intentos alerta a Coordinador y Dirección; credenciales solo en entorno.",
        "Semilla API Universidad Aliada Demo: http://localhost:4010/api/universidad-demo, escala 0–20, notas numéricas; reporte certificado semilla referencia DEMO-HU47-4501.",
    ),
    "HU-53": (
        "Job Hangfire diario de alertas de reporte · GET /api/seguimiento/mi-beca/reportes/{periodo}",
        "Sistema (Hangfire) / becario.demo@ascenso.test / coordinador.demo@ascenso.test",
        "Al vencer la fecha límite de reporte del periodo, ejecutar el job diario y consultar la beca Activa con riesgo de reporte vencido.",
        "Genera ReporteAcademicoNoEntregado y notifica a becario y coordinador con resumen, días de atraso y enlace; no alerta si hay reporte certificado o pausa de todo el periodo; a los 14 días propone consecuencia.",
        "Semilla reportería: riesgo reporteVencido=true para beca 45de…0100; beca 0200 con permanenciaIncumplida=true.",
    ),
    "HU-54": (
        "GET /api/seguimiento/mi-beca/permanencia/{periodo} · GET /api/seguimiento/becas/{becaId}/linea-de-tiempo",
        "becario.demo@ascenso.test / coordinador.demo@ascenso.test (2FA)",
        "Tras entregar o recibir un reporte académico, consultar la evaluación de permanencia del periodo 2026-2 frente a las condiciones del programa.",
        "Resultado Cumple o No cumple con cada condición esperada vs obtenida; llamado de atención automático no cambia el estado; propuesta de suspensión/revocación solo notifica; la beca no cambia sola; el becario ve el siguiente paso.",
        "Semilla condiciones: promedio mínimo 12 y renovación 14; reporte certificado de 0200 con 17/20 e Inscrito.",
    ),
    "HU-55": (
        "GET /api/seguimiento/becas/incumplimientos · POST /api/seguimiento/becas/consecuencias/{id}/otp · POST .../confirmar · POST .../ajustar · POST .../descartar",
        "coordinador.demo@ascenso.test (2FA)",
        "Abrir Incumplimientos por decidir con una propuesta de permanencia, revisar condiciones/historial y confirmar, ajustar o descartar con justificación.",
        "Confirmar suspensión pasa a HU-45; confirmar revocación pide OTP y continúa por HU-48; ajustar cambia la consecuencia dejando bitácora de propuesta/elegida; descartar deja la beca igual y notifica; justificación obligatoria.",
        "Requiere reporte con incumplimiento (HU-51/54); semilla reportería marca permanenciaIncumplida=true para beca 45de…0200.",
    ),
    "HU-56": (
        "GET/POST /api/seguimiento/becas/{becaId}/renovaciones",
        "becario.demo@ascenso.test",
        "Con ventana de renovación abierta y beca Activa/Renovada con periodos disponibles, solicitar renovación para 2027-1 y revisar monto y periodos restantes.",
        "Solicitud Pendiente de evaluación ligada a beca y periodo siguiente; reserva monto del siguiente periodo o queda sin presupuesto reservado; rechaza fuera de ventana o duración cumplida; notifica al coordinador.",
        "Semilla calendario: 2026-2 Actual y 2027-1 Futuro; beca 45de…0100 Activa de 4 periodos (1 cubierto); ventana de solicitud 30 días.",
    ),
    "HU-57": (
        "GET /api/seguimiento/renovaciones · POST /api/seguimiento/becas/{becaId}/renovaciones/{renovacionId}/aprobar · POST .../rechazar",
        "coordinador.demo@ascenso.test (2FA)",
        "Abrir Renovaciones por evaluar, revisar permanencia, promedio vs mínimo 14, reserva y disponible; aprobar o rechazar con motivo.",
        "Aprobar → Beca Renovada, periodo cubierto +1 y monto nuevo; exige permanencia Cumple, promedio mínimo y reserva; rechazo libera reserva y al terminar el periodo concluye la beca; notifica a becario y finanzas.",
        "Semilla renovación: promedio mínimo 14, ventana 30 días, excepción a conclusión automática false; usar la solicitud de HU-56.",
    ),
    "HU-58": (
        "Job Hangfire de cierre de renovaciones · GET /api/seguimiento/becas/{becaId}/renovaciones · PUT /internos/renovaciones/{becaId}/contexto",
        "Sistema (Hangfire) / coordinador.demo@ascenso.test",
        "Al cerrar la ventana o el periodo, ejecutar el job de conclusión y revisar becas sin solicitud, con renovación rechazada o con duración cumplida.",
        "Marca RenovacionNoSolicitada y notifica; al terminar el periodo pasa a Concluida, cancela desembolsos Programados/Detenidos y libera no desembolsado y cupo; Pendiente no interrumpe; Suspendida no concluye y alerta; Concluida es definitiva.",
        "Semilla beca Activa de 4 periodos (1 cubierto); el periodo 2027-1 futuro permite preparar el escenario sin concluir la beca semilla.",
    ),
    "HU-59": (
        "GET/POST /api/seguimiento/mi-beca/pausas · DELETE /api/seguimiento/mi-beca/pausas/{solicitudId}",
        "becario.demo@ascenso.test",
        "En Mi beca › Pausas, solicitar una pausa de prueba con motivo, fechas dentro del máximo de 30 días y justificante PDF; luego retirar una solicitud Pendiente.",
        "Solicitud Pendiente con justificante en Firebase; valida inicio no pasado, fin > inicio, duración ≤ máximo y justificante obligatorio; beca y desembolsos no cambian hasta la aprobación; notifica al coordinador.",
        "Semilla plazos: duración máxima de pausa 30 días (areas1-2-3-demo.json); usar fechas futuras compatibles con 2026-2.",
    ),
    "HU-60": (
        "GET /api/seguimiento/pausas · GET /api/seguimiento/pausas/{id}/justificante · POST /api/seguimiento/pausas/{id}/aprobar · POST .../rechazar",
        "coordinador.demo@ascenso.test (2FA)",
        "Abrir Pausas por evaluar, revisar el justificante y los desembolsos afectados, y aprobar o rechazar con motivo.",
        "Aprobar inicia la suspensión por pausa (tipo pausa solicitada) en la fecha de inicio o de inmediato, con revisión igual a la fecha fin y desembolsos Detenidos; no concluye ni revoca ni cambia comprometido; rechazo exige motivo; el regreso usa HU-47.",
        "Requiere solicitud de HU-59; semilla máximo 30 días; la revisión posterior genera alerta HU-46.",
    ),
    "HU-61": (
        "GET /api/seguimiento/mi-beca · GET /api/seguimiento/mi-beca/linea-de-tiempo · GET /api/seguimiento/becas/{becaId}/linea-de-tiempo",
        "becario.demo@ascenso.test / coordinador.demo@ascenso.test (2FA) / direccion.demo@ascenso.test (2FA) / finanzas.demo@ascenso.test (2FA)",
        "Abrir Mi beca › Historial y consultar la línea de tiempo de la beca Activa 45de…0100 y de la Suspendida 45de…0200; filtrar por tipo de evento o periodo.",
        "Línea cronológica completa con hitos, fechas y documentos; detalle por rol (becario ve motivo/acción; coordinador además decisor/justificación); solo lo propio para el becario (acceso ajeno 403).",
        "Semilla hitos: BecaOtorgada (-120), BecaActivada (-119), BecaSuspendida (-10) para 45de…0200; dos becas del mismo titular permiten probar selección.",
    ),
    "HU-62": (
        "GET /api/comunicaciones/notificaciones · POST /api/comunicaciones/notificaciones/{id}/leida · WS /hubs/notificaciones · POST /internos/eventos",
        "postulante.demo@ascenso.test / becario.demo@ascenso.test / coordinador.demo@ascenso.test",
        "Con becario.demo conectado a /hubs/notificaciones, disparar un evento de negocio (respuesta a consulta o pago confirmado) y revisar la campana; marcar la notificación como leída.",
        "Notificación creada en segundo plano con contenido, acción, fecha límite y enlace; aparece en vivo sin recargar si el destinatario está conectado; se marca Leída; fallo de correo deja Fallida con reintento; sin duplicados; no revierte la operación.",
        "Semilla notificaciones 67de…0010 a 0013: PostulacionRecibida, DocumentoRechazado, BecaSuspendida y DesembolsoPagado; dos no leídas.",
    ),
    "HU-63": (
        "GET/PUT /api/comunicaciones/programas/{programaId}/politica-de-comunicacion · .../antelaciones · Job Hangfire comunicaciones-recordatorios-del-dia",
        "coordinador.demo@ascenso.test (2FA) / Sistema (Hangfire)",
        "Revisar la Política de comunicación del programa 8a2c5d10-3b4e-4f61-8c70-00000000c0a1 (antelaciones 7 y 3 días; comité 72 y 24 h; días sin respuesta 2) y ejecutar los recordatorios del día.",
        "Envía recordatorios solo en días configurados y si la tarea sigue pendiente; no envía si ya se cumplió o si la universidad certificó el reporte; contenido indica qué vence, fecha límite y enlace; registra RecordatorioEnviado.",
        "Semilla áreas6-7: antelacionesDias [7, 3], antelacionesDelComiteHoras [72, 24], diasSinRespuesta 2.",
    ),
    "HU-64": (
        "PUT /api/comunicaciones/programas/{programaId}/politica-de-comunicacion/antelaciones-del-comite · GET /api/comunicaciones/notificaciones · Job Hangfire comunicaciones-avisos-y-recordatorios-del-comite",
        "Sistema (Hangfire) / evaluador1.demo@ascenso.test (2FA) / evaluador2.demo@ascenso.test (2FA) / coordinador.demo@ascenso.test (2FA)",
        "Asignar postulaciones (HU-16) y observar el aviso agrupado al evaluador; ejecutar el job a 72 h y 24 h del cierre con evaluaciones pendientes.",
        "Un solo correo/resumen por evaluador con cantidad y fecha límite sin datos socioeconómicos; recordatorio a 72 h y urgencia a 24 h con copia al coordinador; evaluador sin pendientes no recibe; registra RecordatorioAlComiteEnviado.",
        "Semilla evaluadores con comité en programa 8a2c5d10-3b4e-4f61-8c70-00000000c0a1 y política de comité 72/24 horas.",
    ),
    "HU-65": (
        "POST /api/comunicaciones/consultas · GET /api/comunicaciones/consultas/mias · POST /api/comunicaciones/consultas/{id}/mensajes · WS /hubs/consultas",
        "postulante.demo@ascenso.test / becario.demo@ascenso.test",
        "Abrir Mis consultas, crear una consulta nueva ligada a postulación/beca o revisar la semilla 30 'Consulta sobre requisitos de la convocatoria', enviar mensaje y ver la actualización en vivo.",
        "Consulta Abierta con mensaje y adjunto opcional en Firebase; aparece en la bandeja del coordinador sin recargar; reabre si estaba Respondida; no permite escribir si está Cerrada; solo postulaciones/becas propias; notifica al coordinador.",
        "Semilla: consulta 67de0000-0000-4000-8000-000000000030 Abierta de postulante.demo, expediente 123d…0300, mensaje 67de…0031; usar para HU-66.",
    ),
    "HU-66": (
        "GET /api/comunicaciones/consultas/bandeja · GET /api/comunicaciones/consultas/{id} · POST /api/comunicaciones/consultas/{id}/respuestas · POST .../derivacion · POST .../cierre",
        "coordinador.demo@ascenso.test (2FA) / direccion.demo@ascenso.test (2FA) / finanzas.demo@ascenso.test (2FA)",
        "Abrir la bandeja de consultas, responder la consulta semilla abierta, probar derivación y cerrarla; verificar alcance por programa.",
        "Respuesta visible al instante para el usuario y con notificación; estado Respondida; cerrar deja Cerrada; filtros por estado y resaltado si supera días sin respuesta; coordinador solo ve sus programas; Postulante en bandeja recibe 403.",
        "Semilla consulta 67de…0030 Abierta; política diasSinRespuesta=2.",
    ),
    "HU-67": (
        "GET /api/reporteria/mis-becas/privacidad · GET /api/reporteria/becas/{becaId}/consentimiento · POST .../consentimiento/otorgamiento · POST .../consentimiento/retiro",
        "becario.demo@ascenso.test",
        "Entrar a Mi privacidad, revisar qué datos se compartirían con el donante, otorgar o retirar el consentimiento de la beca 45de…0100 y escribir un testimonio.",
        "Sin consentimiento no aparece individualmente en reportes; otorgar guarda fecha, hora y datos autorizados; retirar impide aparecer en reportes posteriores; nunca comparte ingreso familiar, composición ni identificación; eventos en bitácora.",
        "Semilla: consentimiento Otorgado para beca 45de0000-0000-4000-8000-000000000100, becarioId beca4100-0000-4000-8000-000000000001, datos Nombre/Universidad/Carrera/Promedio/Testimonio.",
    ),
    "HU-68": (
        "GET/POST /api/reporteria/reportes-de-impacto · GET /api/reporteria/reportes-de-impacto/{id}/pdf · POST .../envio · POST/GET .../programaciones · GET /api/reporteria/reportes-de-impacto/enlaces/{token}",
        "direccion.demo@ascenso.test (2FA)",
        "En Reportes de impacto, seleccionar donante Fundación Demo Ascenso, programas y periodo 2026-2, generar vista previa, exportar/enviar y probar el enlace público del PDF.",
        "Agregado por programa sin datos personales ni socioeconómicos; sección individual solo con consentimientos Otorgados; grupos pequeños se agrupan en 'Otras'; PDF en Firebase, envío al contacto y ReporteDeImpactoEnviado; enlace público responde 200/404/410 según token (no 401).",
        "Semilla donante 123d0000-0000-4000-8000-000000000500, aporte 50,000; consentimiento beca 45de…0100; programa 8a2c5d10-3b4e-4f61-8c70-00000000c0a1.",
    ),
    "HU-69": (
        "GET /api/reporteria/consolidado-institucional · POST /api/reporteria/consolidado-institucional/exportaciones · GET .../exportaciones/{id} · GET .../archivo",
        "direccion.demo@ascenso.test (2FA)",
        "Abrir Consolidado institucional del periodo 2026-2, filtrar por programa/universidad/carrera y exportar CSV/PDF.",
        "Totales de postulaciones por estado, becarios activos/renovados, presupuesto gestionado y desembolsado con fecha y hora de actualización; filtros coherentes; exportación registrada; no degrada operaciones transaccionales; Coordinador recibe 403.",
        "Semilla: 6 postulaciones proyectadas (123d…0300–0305), 3 becas proyectadas, presupuesto 50,000; anotar fecha/hora de corte.",
    ),
    "HU-70": (
        "GET /api/reporteria/bitacora · POST /internos/eventos · Job Hangfire reporteria-verificar-integridad-de-la-bitacora",
        "Sistema (transversal) / direccion.demo@ascenso.test para verificar",
        "Ejecutar una decisión de negocio (suspender, confirmar pago o revocar en prueba), verificar el registro encadenado y, en copia de prueba, alterar un registro en BD y ejecutar el job de integridad.",
        "Registro completo con fecha/hora del servidor, actor/rol, acción, entidad, estados, justificación y datos sin secretos; actor Sistema con nombre de proceso; registro inmutable (intento genera IntentoDeAlteracionDeBitacora); fallo de bitácora revierte la operación; alteración directa dispara alerta IntegridadDeBitacoraComprometida a Dirección (CA-70.5).",
        "Semilla bitácora reportería: 3 registros (DesembolsoPagado, ConsentimientoOtorgado, BecaSuspendida) con correlación demo-areas67-*; job real reporteria-verificar-integridad-de-la-bitacora.",
    ),
    "HU-71": (
        "GET /api/reporteria/bitacora · GET /api/reporteria/bitacora/{id} · GET /api/reporteria/bitacora/exportar",
        "direccion.demo@ascenso.test (2FA) / coordinador.demo@ascenso.test (2FA, alcance propio)",
        "Abrir Bitácora de auditoría, filtrar por beca 45de…0200, actor o acción BecaSuspendida y exportar CSV o PDF.",
        "Orden cronológico con filtros y detalle; solo lectura sin edición ni borrado; Coordinador solo ve su programa; AdministradorFinanciero y otros roles no autorizados reciben 403; exportación registra BitacoraExportada.",
        "Semilla: BecaSuspendida de 45de…0200 en bitácora reportería (registro 67de…0703); no existe acción de edición en la vista.",
    ),
    "HU-72": (
        "POST /api/reporteria/auditoria/exportaciones/vista-previa · POST .../exportaciones · GET .../exportaciones · GET .../exportaciones/{id} · GET .../paquete · POST .../regeneracion",
        "finanzas.demo@ascenso.test (2FA) / direccion.demo@ascenso.test (2FA)",
        "En Exportación para auditoría, seleccionar programa/periodo o rango, ver la vista previa y generar el paquete en segundo plano; descargar el enlace temporal.",
        "Paquete ZIP con resumen financiero CSV/PDF, desembolsos enmascarados, aportes y documentos desde Firebase (cartas, convenios, comprobantes, actas); sin ingresos ni cuentas completas; sin movimientos informa motivo; notifica al terminar; registra el evento de exportación para auditoría en bitácora con filtros.",
        "Semilla documentos demo/areas123/convenio-demo.pdf y demo/areas123/carta-oferta-demo.pdf; no incluir datos sensibles ni cuentas completas.",
    ),
    "HU-73": (
        "POST /api/identidad/cuentas · POST /api/identidad/cuentas/verificacion/reenvio · POST /api/identidad/cuentas/recuperacion · Keycloak /realms/ascenso/protocol/openid-connect/auth",
        "postulante.demo@ascenso.test / cuenta nueva de prueba",
        "Cerrar sesión y crear una cuenta nueva de postulante con correo de prueba, verificar el enlace, iniciar sesión y probar correo duplicado y recuperación.",
        "Cuenta pendiente de verificación con rol Postulante; el enlace activa y permite login; sin verificar bloquea; correo duplicado rechaza sin revelar datos; 5 intentos fallidos bloquean 15 min y avisan; la misma cuenta obtiene rol Becario al aceptar oferta (CA-73.5).",
        "Alta, reenvío y recuperación son AllowAnonymous; usar correo sintético; no usar ni mostrar contraseñas reales en capturas.",
    ),
    "HU-74": (
        "Portal /login (Keycloak PKCE + TOTP) · GET /api/identidad/mis-permisos",
        "coordinador.demo@ascenso.test / direccion.demo@ascenso.test / finanzas.demo@ascenso.test / evaluador1.demo@ascenso.test / evaluador2.demo@ascenso.test",
        "Iniciar sesión con una cuenta de personal y verificar que exige segundo factor TOTP; repetir con postulante.demo (sin 2FA) y probar una llamada directa sin amr=otp.",
        "Personal con rol compuesto RequiereSegundoFactor no accede sin TOTP; 5 códigos inválidos bloquean 15 min y registran evento; la API rechaza sesión sin amr=otp (401/403 según servicio); Postulante/Becario no reciben 2FA; sesión verificada registra SesionIniciadaConDosPasos.",
        "Roles con 2FA: Coordinador, MiembroDelComite, AdministradorFinanciero, Direccion y PersonalInterno; los secretos TOTP son locales y no se versionan.",
    ),
    "HU-75": (
        "GET/POST /api/identidad/usuarios · GET/PUT /api/identidad/usuarios/{id} · PUT .../tipo-y-alcance · POST .../desactivar · .../reactivar · .../restablecer-segundo-factor · DELETE ...",
        "direccion.demo@ascenso.test (2FA)",
        "Abrir Identidad › Usuarios, revisar las 5 cuentas de personal y 2 de postulante/becario semilla; crear un usuario interno de prueba, cambiar alcance, desactivar/reactivar y probar correo duplicado.",
        "Alta Activa con invitación; correo duplicado rechaza; alcance por programa se aplica de inmediato; desactivar cierra sesiones y anula evaluaciones EnBorrador; sin borrado físico con decisiones; impide desactivar la última Dirección; registra eventos.",
        "Semilla: direccion, coordinador, finanzas, evaluador1 interno y evaluador2 externo + postulante y becario; coordinador con programa 8a2c5d10-3b4e-4f61-8c70-00000000c0a1.",
    ),
    "HU-76": (
        "GET/POST /api/identidad/tipos-de-usuario · GET/PUT/DELETE /api/identidad/tipos-de-usuario/{codigo} · POST .../permisos/vista-previa · PUT .../permisos · GET /api/identidad/permisos",
        "direccion.demo@ascenso.test (2FA)",
        "Abrir Tipos de usuario, ver los tipos base y permisos, probar la vista previa de cambio de permisos, guardar un cambio reversible y verificar incompatibles y tipo en uso.",
        "Cambios aplican a usuarios del tipo desde la siguiente operación y quedan en bitácora con lista anterior/nueva; rechaza combinación evaluar + emitir ranking; no elimina tipo con usuarios activos; no quita gestionar usuarios a Dirección; la vista previa muestra afectados.",
        "Tipos base: Coordinador, MiembroDelComite, AdministradorFinanciero y Direccion; permisos dinámicos D-A7-08 evaluados por Administración.",
    ),
    "HU-77": (
        "GET /api/identidad/mis-permisos · POST /internos/autorizacion/decidir · POST /internos/autorizacion/accesos-denegados · GET /internos/autorizacion/contexto/{usuarioId} · GET /postulantes/{id}",
        "direccion.demo@ascenso.test / coordinador.demo@ascenso.test / evaluador1.demo@ascenso.test / finanzas.demo@ascenso.test",
        "Probar acceso cruzado por URL/servicio: becario pide desembolsos ajenos, evaluador intenta confirmar pago, finanzas intenta editar rúbrica, reportería sin permiso consulta postulación, coordinador con conflicto abre expediente y 10 accesos denegados.",
        "La API valida JWT, rol, 2FA, permiso dinámico y alcance/dueño; devuelve 403/404 sin revelar existencia; omite datos socioeconómicos sin permiso; bloquea conflicto; registra AccesoDenegado y alerta a Dirección tras 10 intentos; el evaluador solo ve su propia evaluación.",
        "Escenarios base en la hoja Casos_Seguridad_401_403; la política D-A7-08 se resuelve desde Administración; no confiar en ocultar botones en el frontend.",
    ),
    "HU-78": (
        "GET /api/calendario/periodo-actual · GET /api/calendario/periodos · POST /api/calendario/periodos · PUT/DELETE /api/calendario/periodos/{codigo} · POST /api/calendario/periodos/{codigo}/activacion-anticipada",
        "direccion.demo@ascenso.test (2FA) / consulta pública sin token",
        "Abrir Calendario académico, revisar periodo Actual 2026-2 y Futuro 2027-1, crear un periodo de prueba sin solapamiento y probar activación anticipada, edición y eliminación en uso.",
        "Código AAAA-N único, inicio < fin y sin solapamiento; se guarda Futuro; exactamente un Actual en todo momento; al iniciar cambia automáticamente y conserva Anterior; no elimina periodo en uso; la consulta pública responde sin JWT.",
        "Semilla calendario: 2026-2 Actual (67de…0001, -75/+75 días) y 2027-1 Futuro (67de…0002, +76/+200); no activar 2027-1 antes de terminar los flujos de 2026-2.",
    ),
    "HU-79": (
        "POST /api/conflictos-de-interes · GET /api/conflictos-de-interes/mios · GET /api/conflictos-de-interes/reasignaciones · PUT /api/conflictos-de-interes/reasignaciones/{id}/alterno · GET /api/conflictos-de-interes (M2M)",
        "coordinador.demo@ascenso.test (2FA) / direccion.demo@ascenso.test (2FA)",
        "Con coordinador.demo, buscar al postulante sin abrir el expediente, declarar conflicto de interés con causa y explicación; luego con direccion.demo abrir reasignaciones y asignar alterno.",
        "Conflicto irreversible en bitácora con persona, postulante, causa y hora; quita postulación y beca de las bandejas del coordinador y bloquea el expediente; Dirección recibe aviso y reasigna responsable; se mantiene en ciclos siguientes.",
        "La consulta GET /api/conflictos-de-interes usa política ServicioInterno; usar postulante semilla V-26111222; no declarar sobre la beca que se usará en E2E sin coordinador alterno.",
    ),
    "HU-80": (
        "GET /api/reporteria/panel-de-indicadores · GET /api/reporteria/panel-de-indicadores/{indicador} · WS /hubs/indicadores",
        "direccion.demo@ascenso.test (2FA)",
        "Abrir Panel de indicadores del periodo 2026-2 con todos los programas, revisar los cuatro indicadores y mantener la pantalla abierta mientras se confirma un desembolso en otro navegador.",
        "Muestra postulantes activos, tasa de aprobación (Otorgadas / decisiones finales), presupuesto ejecutado vs disponible y becarios en riesgo; se actualiza en vivo por SignalR; filtra por periodo/programa/universidad; lee el modelo de consulta sin afectar transacciones; muestra última actualización al reconectar.",
        "Semilla proyección reportería: 6 postulaciones, 3 becas, presupuesto 50,000 (comprometido 7,680 / desembolsado 200 / disponible 42,120), riesgo reporteVencido 0100 y permanenciaIncumplida 0200.",
    ),
}


# ---------------------------------------------------------------------------
# Casos de seguridad 401/403 (sección 5 de matriz-roles.md + rutas internas)
# ---------------------------------------------------------------------------
# Tupla: (id, área, microservicio / ruta, actor / token, qué hacer, respuesta esperada, evidencia/notas)
CASOS_SEGURIDAD: list[tuple[str, str, str, str, str, str, str]] = [
    ("SEG-01", "Área 1 · Postulaciones", "postulaciones · GET /mis-postulaciones", "Sin token (sin cabecera Authorization)", "Invocar GET /mis-postulaciones sin JWT.", "401 Unauthorized", "No debe responder datos del postulante; la política Postulante ni siquiera se evalúa."),
    ("SEG-02", "Área 1 · Postulaciones", "postulaciones · GET /mis-postulaciones", "JWT válido de Becario (becario.demo) o Coordinador (coordinador.demo, 2FA)", "Invocar el endpoint con un JWT válido que no tenga rol Postulante.", "403 Forbidden", "Política Postulante; verificar también con Coordinador autorizado."),
    ("SEG-03", "Área 1 · Postulaciones", "postulaciones · GET /verificacion/ciclos", "JWT Coordinador sin amr=otp", "Invocar la bandeja de verificación con sesión de Coordinador sin segundo factor.", "403 Forbidden", "Política CoordinadorDelPrograma exige 2FA amr=otp."),
    ("SEG-04", "Área 2 · Evaluación", "evaluacion · GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/rubrica", "Sin token", "Invocar la rúbrica del ciclo sin JWT.", "401 Unauthorized", "Rechazo previo a la autorización por política."),
    ("SEG-05", "Área 2 · Evaluación", "evaluacion · GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/rubrica", "JWT AdministradorFinanciero con 2FA (finanzas.demo)", "Invocar la rúbrica con Finanzas autenticado y 2FA.", "403 Forbidden", "CA-77.8: solo Coordinador/PersonalInterno; Finanzas no edita rúbricas."),
    ("SEG-06", "Área 2 · Evaluación", "evaluacion · GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/rubrica", "JWT Coordinador sin amr=otp", "Invocar la rúbrica con Coordinador sin segundo factor.", "403 Forbidden", "La política CoordinadorDelPrograma exige amr=otp."),
    ("SEG-07", "Área 2 · Evaluación", "evaluacion · GET /api/evaluacion/ciclos/{ciclo}/ranking/emitido", "JWT Coordinador con 2FA (coordinador.demo)", "Invocar el ranking emitido con rol humano.", "403 Forbidden", "Ruta M2M: solo ServicioInterno + azp autorizado (EVALUACION_RANKING_POSTULACIONES_CLIENT_ID)."),
    ("SEG-08", "Área 3 · Programas", "programas · POST /api/programas", "Sin token", "Intentar registrar un programa sin JWT.", "401 Unauthorized", "No se crea programa ni se evalúa autorización dinámica."),
    ("SEG-09", "Área 3 · Programas", "programas · POST /api/programas", "JWT Postulante (postulante.demo) o Coordinador con 2FA", "Intentar registrar un programa con rol distinto de Dirección.", "403 Forbidden", "Política RequiereDireccion2FA."),
    ("SEG-10", "Área 3 · Programas", "programas · POST /api/programas", "JWT Direccion sin amr=otp (direccion.demo)", "Intentar registrar un programa con Dirección sin segundo factor.", "403 Forbidden", "Aunque el rol es correcto, falta amr=otp."),
    ("SEG-11", "Área 3 · Programas", "programas · POST /api/programas/donantes", "JWT Coordinador con 2FA", "Intentar registrar un donante con Coordinador.", "403 Forbidden", "Política RequiereFinanzasODireccion2FA."),
    ("SEG-12", "Área 3 · Programas", "programas · POST /api/programas/beneficios-para-postular", "JWT Coordinador con 2FA", "Invocar la ruta de beneficios para postular con rol humano.", "403 Forbidden", "Ruta M2M pura: solo Integracion."),
    ("SEG-13", "Área 4 · Desembolsos", "desembolsos · GET /api/desembolsos/becas-por-programar", "Sin token", "Invocar la bandeja de becas por programar sin JWT.", "401 Unauthorized", "Finanzas requiere JWT válido y 2FA."),
    ("SEG-14", "Área 4 · Desembolsos", "desembolsos · GET /api/desembolsos/becas-por-programar", "JWT Becario (becario.demo) o Coordinador con 2FA", "Invocar la bandeja con Becario y con Coordinador.", "403 Forbidden", "Política AdministradorFinanciero."),
    ("SEG-15", "Área 4 · Desembolsos", "desembolsos · GET /api/desembolsos/mi-beca/desembolsos", "JWT Postulante (postulante.demo)", "Invocar Mi beca desembolsos con Postulante sin rol Becario.", "403 Forbidden", "Política Becario; además exige claim becarioId válido."),
    ("SEG-16", "Área 4 · Desembolsos", "desembolsos · GET /api/desembolsos/becas-por-programar", "JWT AdministradorFinanciero sin amr=otp", "Invocar la bandeja con Finanzas sin segundo factor.", "403 Forbidden", "La política AdministradorFinanciero exige 2FA."),
    ("SEG-17", "Área 4 · Desembolsos", "desembolsos · POST /internos/eventos", "Sin token", "Enviar un evento interno a Desembolsos sin JWT.", "401 Unauthorized", "Ruta interna/M2M; no es anónima."),
    ("SEG-18", "Área 4 · Desembolsos", "desembolsos · POST /internos/eventos", "JWT de rol humano (Coordinador o Becario)", "Enviar el evento interno con un JWT humano válido.", "403 Forbidden", "Política Integracion: solo token de servicio."),
    ("SEG-19", "Área 5 · Gestión de Becas", "gestion-de-becas · GET /api/seguimiento/renovaciones", "Sin token", "Invocar la bandeja de renovaciones sin JWT.", "401 Unauthorized", "Bandeja protegida para Coordinador."),
    ("SEG-20", "Área 5 · Gestión de Becas", "gestion-de-becas · GET /api/seguimiento/renovaciones", "JWT Postulante o Becario", "Invocar renovaciones con Postulante y con Becario.", "403 Forbidden", "Atributo Roles = Coordinador."),
    ("SEG-21", "Área 5 · Gestión de Becas", "gestion-de-becas · GET /api/seguimiento/mi-beca/reportes/{periodo}", "JWT Coordinador con 2FA", "Invocar el reporte académico del becario con Coordinador.", "403 Forbidden", "Política Becario; el dato es del titular."),
    ("SEG-22", "Área 5 · Gestión de Becas", "gestion-de-becas · GET /api/seguimiento/renovaciones", "JWT Coordinador sin amr=otp", "Invocar renovaciones con Coordinador sin segundo factor.", "403 Forbidden", "Verificación manual TieneSegundoFactor en la acción."),
    ("SEG-23", "Área 5 · Gestión de Becas", "gestion-de-becas · POST /internos/eventos", "JWT de rol humano", "Enviar un evento interno a Gestión de Becas con JWT humano.", "403 Forbidden", "Política Integracion; 401 si falta completamente el token."),
    ("SEG-24", "Área 6 · Comunicaciones", "comunicaciones · GET /api/comunicaciones/consultas/mias", "Sin token", "Consultar Mis consultas sin JWT.", "401 Unauthorized", "Política Solicitante."),
    ("SEG-25", "Área 6 · Comunicaciones", "comunicaciones · GET /api/comunicaciones/consultas/mias", "JWT Coordinador con 2FA", "Consultar Mis consultas con Coordinador.", "403 Forbidden", "Política Solicitante (Postulante/Becario)."),
    ("SEG-26", "Área 6 · Comunicaciones", "comunicaciones · POST /api/comunicaciones/consultas", "JWT Coordinador con 2FA", "Abrir una consulta como Coordinador.", "403 Forbidden", "Política Solicitante; el personal responde, no abre consultas de solicitante."),
    ("SEG-27", "Área 6 · Comunicaciones", "comunicaciones · GET /api/comunicaciones/consultas/bandeja", "JWT Postulante", "Abrir la bandeja de consultas con Postulante.", "403 Forbidden", "Política Personal (con 2FA para personal)."),
    ("SEG-28", "Área 6 · Comunicaciones", "comunicaciones · GET /api/comunicaciones/consultas/bandeja", "JWT Coordinador sin amr=otp", "Abrir la bandeja con Coordinador sin segundo factor.", "401 Unauthorized", "SesionConDosPasosMiddleware responde 401 con WWW-Authenticate insufficient_user_authentication y título Sesion.SegundoFactorRequerido."),
    ("SEG-29", "Área 6 · Comunicaciones", "comunicaciones · POST /internos/eventos", "Sin token", "Enviar un evento interno a Comunicaciones sin JWT.", "401 Unauthorized", "Ruta interna/M2M."),
    ("SEG-30", "Área 6 · Comunicaciones", "comunicaciones · POST /internos/eventos", "JWT de rol humano", "Enviar el evento interno con JWT humano.", "403 Forbidden", "Política ServicioInterno."),
    ("SEG-31", "Área 6 · Reportería", "reporteria · GET /api/reporteria/panel-de-indicadores", "Sin token", "Consultar el panel de indicadores sin JWT.", "401 Unauthorized", "Política Personal."),
    ("SEG-32", "Área 6 · Reportería", "reporteria · GET /api/reporteria/panel-de-indicadores", "JWT Postulante", "Consultar el panel con Postulante.", "403 Forbidden", "Política Personal; además el handler aplica permiso D-A7-08."),
    ("SEG-33", "Área 6 · Reportería", "reporteria · GET /api/reporteria/panel-de-indicadores", "JWT M2M Integracion (client_credentials)", "Consultar el panel con token de servicio Integración.", "403 Forbidden", "Política Personal: no acepta roles técnicos M2M."),
    ("SEG-34", "Área 6 · Reportería", "reporteria · GET /api/reporteria/panel-de-indicadores", "JWT Coordinador sin amr=otp", "Consultar el panel con Coordinador sin segundo factor.", "401 Unauthorized", "SesionConDosPasosMiddleware / Sesion.SegundoFactorRequerido."),
    ("SEG-35", "Área 7 · Administración", "administracion · GET /api/identidad/usuarios", "Sin token", "Listar usuarios internos sin JWT.", "401 Unauthorized", "Política Personal."),
    ("SEG-36", "Área 7 · Administración", "administracion · GET /internos/usuarios/{id}/permisos", "Sin token", "Consultar permisos internos por id sin JWT.", "401 Unauthorized", "Ruta interna/M2M; política ServicioInterno."),
    ("SEG-37", "Área 7 · Administración", "administracion · GET /api/identidad/usuarios", "JWT Postulante o Integracion", "Listar usuarios con Postulante y con token M2M Integración.", "403 Forbidden", "Política Personal; no acepta cuentas de portal ni M2M."),
    ("SEG-38", "Área 7 · Administración", "administracion · GET /internos/usuarios/{id}/permisos", "JWT de rol humano (Coordinador con 2FA)", "Consultar permisos internos con JWT humano.", "403 Forbidden", "Ruta de política ServicioInterno pura."),
    ("SEG-39", "Área 7 · Administración", "administracion · GET /api/identidad/usuarios", "JWT Direccion sin amr=otp", "Listar usuarios con Dirección sin segundo factor.", "401 Unauthorized", "SesionConDosPasosMiddleware / Sesion.SegundoFactorRequerido."),
    ("SEG-40", "Transversal M2M", "administracion · POST /api/identidad/otp/emitir", "Sin token", "Emitir un OTP interno sin JWT.", "401 Unauthorized", "Ruta interna /api/identidad/otp/*."),
    ("SEG-41", "Transversal M2M", "administracion · POST /api/identidad/otp/emitir", "JWT de rol humano (Coordinador con 2FA)", "Emitir un OTP interno con JWT humano.", "403 Forbidden", "Política ServicioInterno; solo token de servicio."),
    ("SEG-42", "Transversal M2M", "administracion · GET /api/conflictos-de-interes", "JWT de rol humano (Coordinador con 2FA)", "Consultar conflictos por la ruta interna con JWT humano.", "403 Forbidden", "La consulta M2M usa política ServicioInterno; la declaración es POST /api/conflictos-de-interes con política Personal."),
    ("SEG-43", "Transversal M2M", "gestion-de-becas · GET /api/seguimiento/becas/{becaId}", "JWT de rol humano (Coordinador con 2FA)", "Consultar el detalle interno de beca con JWT humano.", "403 Forbidden", "Política Integracion pura en la ruta interna de seguimiento."),
    ("SEG-44", "Transversal M2M", "evaluacion · GET /internos/auditoria/documentos/{documentoId}", "Sin token", "Descargar un documento de auditoría sin JWT.", "401 Unauthorized", "Ruta /internos/* protegida por la política interna de auditoría."),
    ("SEG-45", "Transversal M2M", "evaluacion · GET /internos/auditoria/documentos/{documentoId}", "JWT de rol humano (Direccion con 2FA)", "Descargar un documento de auditoría con JWT humano.", "403 Forbidden", "Política interna de auditoría: solo Integracion (+ azp si está configurado)."),
    ("SEG-46", "Transversal M2M", "programas · POST /internos/eventos", "Sin token", "Enviar un evento interno a Programas sin JWT.", "401 Unauthorized", "Ningún endpoint interno es anónimo (0 de 77)."),
    ("SEG-47", "Transversal M2M", "programas · POST /internos/eventos", "JWT de rol humano (Coordinador con 2FA)", "Enviar el evento interno con JWT humano.", "403 Forbidden", "Política IntegracionDeEventos solo acepta M2M o rol autorizado; usar rol humano sin autorización."),
]


# ---------------------------------------------------------------------------
# Flujos de integración E2E
# ---------------------------------------------------------------------------
# Tupla: (id, flujo, áreas/servicios, datos semilla, pasos en vivo, resultado esperado, evidencia/notas)
FLUJOS_E2E: list[tuple[str, str, str, str, str, str, str]] = [
    (
        "E2E-01",
        "Postulación → Evaluación → Oferta → Desembolso con OTP",
        "Área 1 Postulaciones · Área 2 Evaluación · Área 3 Programas · Área 4 Desembolsos · Área 6 Comunicaciones",
        "Beca Ascenso Demo 2026 · programa 8a2c5d10-3b4e-4f61-8c70-00000000c0a1 · ciclo 2026-2 (123d…0200) · postulación 300/301 · postulante.demo · coordinador.demo · evaluador1/2.demo · finanzas.demo · cuenta •••• 4501",
        "1) Postulante completa perfil/documentos y envía: POST /ciclos/{cicloId}/postulaciones, POST /postulaciones/{id}/documentos/{tipo}, POST /postulaciones/{id}/envio.\n2) Coordinador verifica documentos y asigna evaluadores/rúbrica: POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/asignaciones (job abrir-y-cerrar-ciclos si cierra ventana).\n3) Evaluadores declaran sin conflicto y envían evaluación: POST /api/evaluacion/mis-evaluaciones/{evaluacionId}/envio.\n4) Coordinador cierra revisión, consolida y emite ranking: POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/revision/cierre, .../ranking/consolidacion, .../ranking/emision.\n5) Coordinador emite oferta: POST /api/programas/{id}/ofertas; Postulante acepta: POST /api/programas/ofertas/{id}/aceptacion.\n6) Becario carga compromiso: POST /api/programas/becas/{becaId}/compromiso/versiones; Coordinador aprueba: POST /api/programas/compromisos/{id}/aprobacion → Beca Activa.\n7) Finanzas programa calendario: POST /api/desembolsos/becas/{becaId}/calendario; confirma pago con OTP: POST /api/desembolsos/{desembolsoId}/confirmacion/solicitud → .../confirmacion.",
        "Postulación Otorgada, oferta Aceptada, compromiso Aprobado y beca Activa; desembolso Pagado con OTP; comprometido baja y desembolsado sube; notificaciones y bitácora encadenada en cada paso; el OTP nunca se captura en evidencias.",
        "Usar una beca/postulación de prueba o continuar desde las semillas; no reutilizar las becas 45de…0100/0200 si se necesitan en E2E-02/E2E-03; el job de cierre es idempotente.",
    ),
    (
        "E2E-02",
        "Liberación de cupo/presupuesto al cancelar o revocar beca",
        "Área 3 Programas · Área 4 Desembolsos · Área 5 Gestión de Becas · Área 2 Evaluación (lista de espera) · Área 6",
        "Beca Ascenso Demo 2026 (programa 8a2c…c0a1, cupo 10, presupuesto total 50,000, disponible 42,120) · oferta/beca creada en E2E-01 o beca nueva · coordinador.demo · finanzas.demo · lista de espera del ciclo consolidado 201",
        "1) Registrar línea base con GET /api/programas/{id}/presupuesto, GET /api/programas/{id}/reservas y cupo del programa.\n2) Liberar una reserva por rechazo o expiración de oferta: POST /api/programas/ofertas/{id}/rechazo o job programas-expirar-ofertas; también POST /api/programas/{id}/reservas/{origenId}/liberacion (M2M).\n3) Revocar una beca de prueba con OTP: POST /api/seguimiento/becas/{becaId}/revocar/otp → POST /api/seguimiento/becas/{becaId}/revocar.\n4) Verificar desembolsos cancelados y estado para pagos: GET /api/seguimiento/becas/{becaId}/estado-para-pagos y GET /api/programas/{id}/presupuesto.\n5) Revisar propuesta de lista de espera: POST /api/evaluacion/integracion/eventos/cupo-liberado y GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/lista-de-espera.",
        "El comprometido baja por el monto no desembolsado y el cupo disponible sube 1; desembolsos Programados/Detenidos pasan a Cancelados; los Pagados se conservan; la liberación es idempotente una sola vez; si la lista está vigente se propone el siguiente sin autoasignación; bitácora registra BecaRevocada, DesembolsoCancelado y PresupuestoLiberado.",
        "Usar una beca de prueba creada en E2E-01; documentar el antes/después de presupuesto y cupo; no revocar las becas semilla que se usarán en la defensa.",
    ),
    (
        "E2E-03",
        "Suspensión → Alerta HU-46 → Reactivación DEMO-HU47-4501",
        "Área 5 Gestión de Becas · Área 4 Desembolsos · Área 7 Administración · Área 6 Comunicaciones",
        "Beca 45de0000-0000-4000-8000-000000000200 Suspendida · suspensión 45de…0006 con revisión vencida ayer · cuota 7 Detenida · periodo 2026-2 · constancia certificada DEMO-HU47-4501 (17/20, Inscrito) · coordinador.demo · becario.demo · cuenta •••• 4501",
        "1) Coordinador abre /desembolsos/alertas-suspension y valida la alerta de revisión vencida con GET /api/desembolsos/alertas/revision-de-suspension (opcionalmente job diario de HU-46).\n2) Abrir la beca 45de…0200 y verificar motivo, acción esperada, cuota 7 Detenida y constancia de matrícula con origen Constancia y referencia DEMO-HU47-4501.\n3) Confirmar estatus académico verificado y reactivar con justificación: POST /api/seguimiento/becas/45de0000-0000-4000-8000-000000000200/reactivar.\n4) Verificar estado y eventos en GET /api/seguimiento/becas/{becaId}, /api/seguimiento/becas/{becaId}/linea-de-tiempo y centro de notificaciones.",
        "Beca Suspendida→Activa; suspensión Resuelta; cuota 7 Detenida→Programada en el periodo vigente; eventos BecaReactivada y DesembolsoReanudado; notificación a becario y finanzas; la alerta deja de repetirse; el calendario 2026-2 queda disponible.",
        "Referencia exacta DEMO-HU47-4501; si la propagación financiera no actualiza la proyección de pagos, revisar los servicios de eventos/Outbox configurados; no revocar esta beca antes de la reactivación.",
    ),
    (
        "E2E-04",
        "Reporte académico → Permanencia → Renovación",
        "Área 5 Gestión de Becas · Área 3 Programas · Área 4 Desembolsos · Área 6 Comunicaciones",
        "Beca 45de0000-0000-4000-8000-000000000100 Activa (2026-2) · calendario 2027-1 Futuro (67de…0002) · periodo 2026-2 Actual (67de…0001) · condiciones promedio mínimo 12 / renovación 14 · ventana 30 días · becario.demo · coordinador.demo",
        "1) Becario entrega el reporte 2026-2 con POST /api/seguimiento/mi-beca/reportes (promedio, materias, estado de matrícula y constancias); consultar GET /api/seguimiento/mi-beca/permanencia/2026-2.\n2) Con permanencia Cumple y ventana abierta, solicitar renovación para 2027-1: POST /api/seguimiento/becas/45de…0100/renovaciones (verifica reserva HU-33).\n3) Coordinador abre GET /api/seguimiento/renovaciones, revisa promedio ≥ 14, permanencia y reserva, y aprueba: POST /api/seguimiento/becas/{becaId}/renovaciones/{renovacionId}/aprobar.\n4) Finanzas verifica disponibilidad y programación de desembolsos del nuevo periodo (HU-42); revisar notificaciones y bitácora.",
        "Reporte Recibido; permanencia Cumple/No cumple trazada; solicitud Pendiente con reserva; al aprobar la beca queda Renovada con un periodo cubierto más y monto del nuevo periodo; si no cumple se rechaza con motivo y libera la reserva; notifica a becario y finanzas.",
        "Si el reporte no cumple, demostrar el rechazo y el cierre al terminar el periodo (HU-58); 2027-1 existe como periodo Futuro en el calendario.",
    ),
    (
        "E2E-05",
        "Notificación SignalR en vivo + Bitácora íntegra CA-70.5",
        "Área 6 Comunicaciones y Reportería · Área 4 Desembolsos · Área 5 Gestión de Becas · Área 7 Administración (transversal)",
        "cuenta becario.demo con notificaciones 67de…0010–0013 (2 no leídas) · hub /hubs/notificaciones · bitácora reportería con 3 registros · job reporteria-verificar-integridad-de-la-bitacora · direccion.demo · finanzas.demo",
        "1) Abrir sesión de becario.demo en /comunicaciones/notificaciones y confirmar conexión SignalR a /hubs/notificaciones con el JWT (sin exponerlo).\n2) En otra sesión, ejecutar un evento notificable: responder una consulta (HU-66), confirmar un pago (HU-43) o suspender/reactivar; observar la notificación en vivo sin recargar.\n3) Marcar leída: POST /api/comunicaciones/notificaciones/{id}/leida y verificar GET /api/comunicaciones/notificaciones.\n4) Dirección abre /reporteria/bitacora y filtra por entidad/acción; verificar hash encadenado, actor, estados y justificación; en copia de prueba, alterar un registro en BD y ejecutar el job reporteria-verificar-integridad-de-la-bitacora.",
        "Notificación en vivo y persistida en el centro de notificaciones; marcado Leída; bitácora con registro completo encadenado e inmutable; si se altera directamente la BD, el job detecta y registra IntegridadDeBitacoraComprometida/alerta a Dirección (CA-70.5); la operación de negocio no se revierte por un fallo de notificación.",
        "No mostrar JWT ni TOTP en pantalla; la prueba de alteración debe hacerse en copia/entorno aislado, nunca sobre la BD de la demo que se usará para la defensa.",
    ),
    (
        "E2E-06",
        "Conflicto de interés + Reasignación",
        "Área 2 Evaluación · Área 7 Administración · Área 6 Comunicaciones",
        "Postulación 305 (evaluacionPendiente) con evaluador1 Enviada 8.0 y evaluador2 Asignada · postulación 303 En discrepancia (9.0 vs 5.0) · evaluador1/2.demo · coordinador.demo · direccion.demo",
        "1) Evaluador2 abre GET /api/evaluacion/mis-evaluaciones, selecciona la evaluación Asignada de la postulación 305 y declara conflicto: POST /api/evaluacion/mis-evaluaciones/{evaluacionId}/declaracion-de-conflicto.\n2) Coordinador verifica la evaluación Anulada y la postulación en GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/evaluaciones/requieren-reasignacion; reasigna a otro miembro disponible con POST /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/asignaciones (o excepción justificada).\n3) Con coordinador.demo declarar conflicto con un postulante: POST /api/conflictos-de-interes; con direccion.demo abrir GET /api/conflictos-de-interes/reasignaciones y asignar alterno: PUT /api/conflictos-de-interes/reasignaciones/{id}/alterno.\n4) Verificar bloqueo del coordinador original al expediente (403) y eventos en bitácora.",
        "Evaluación anulada por conflicto y excluida del consolidado; la postulación sale de la bandeja del evaluador y vuelve a asignación sin conflicto; el conflicto del coordinador es irreversible, bloquea el expediente y Dirección reasigna responsable; bitácora registra ConflictoDeInteresDeclarado y ResponsableReasignado; se emiten notificaciones.",
        "Usar la evaluación Asignada semilla de evaluador2 en 305; si no hay tercer miembro activo, agregar uno con HU-14 o resolver la discrepancia por confirmación justificada (HU-22).",
    ),
]


# ---------------------------------------------------------------------------
# Utilidades de estilo
# ---------------------------------------------------------------------------
BORDE_FINO = Side(style="thin", color=BORDE)


def color_fondo(color: str) -> PatternFill:
    return PatternFill("solid", fgColor=color)


def preparar_hoja(ws, tab_color: str = TURQUESA, freeze: str = "A2") -> None:
    ws.sheet_view.showGridLines = False
    ws.sheet_properties.tabColor = tab_color
    ws.freeze_panes = freeze


def ajustar_anchos(ws, anchos: list[int]) -> None:
    for i, ancho in enumerate(anchos, 1):
        ws.column_dimensions[get_column_letter(i)].width = ancho


def pintar_encabezado(ws, fila: int, col_ini: int, col_fin: int, altura: int = 30) -> None:
    for col in range(col_ini, col_fin + 1):
        c = ws.cell(fila, col)
        c.font = Font(name=FUENTE, bold=True, color=BLANCO, size=11)
        c.fill = color_fondo(AZUL)
        c.alignment = Alignment(horizontal="center", vertical="center", wrap_text=True)
        c.border = Border(left=BORDE_FINO, right=BORDE_FINO, top=BORDE_FINO, bottom=BORDE_FINO)
    ws.row_dimensions[fila].height = altura


def pintar_titulo_bloque(ws, fila: int, col_ini: int, col_fin: int, texto: str) -> None:
    ws.merge_cells(start_row=fila, start_column=col_ini, end_row=fila, end_column=col_fin)
    c = ws.cell(fila, col_ini, texto)
    c.font = Font(name=FUENTE, bold=True, color=BLANCO, size=11)
    c.fill = color_fondo(TURQUESA)
    c.alignment = Alignment(horizontal="left", vertical="center", indent=1)
    c.border = Border(left=BORDE_FINO, right=BORDE_FINO, top=BORDE_FINO, bottom=BORDE_FINO)
    ws.row_dimensions[fila].height = 24


def pintar_filas(
    ws,
    fila_ini: int,
    fila_fin: int,
    col_ini: int,
    col_fin: int,
    columnas_centradas: set[int] | None = None,
    columnas_numero: dict[int, str] | None = None,
) -> None:
    columnas_centradas = columnas_centradas or set()
    columnas_numero = columnas_numero or {}
    for fila in range(fila_ini, fila_fin + 1):
        fondo = CLARO if fila % 2 == 0 else ALTERNO
        for col in range(col_ini, col_fin + 1):
            c = ws.cell(fila, col)
            c.font = Font(name=FUENTE, color=AZUL, size=10)
            c.fill = color_fondo(fondo)
            horizontal = "center" if col in columnas_centradas else "left"
            c.alignment = Alignment(horizontal=horizontal, vertical="center" if horizontal == "center" else "top", wrap_text=True)
            c.border = Border(left=BORDE_FINO, right=BORDE_FINO, top=BORDE_FINO, bottom=BORDE_FINO)
            if col in columnas_numero:
                c.number_format = columnas_numero[col]


def ajustar_altura_filas(ws, fila_ini: int, fila_fin: int, col_ini: int, col_fin: int, min_altura: int = 26, max_altura: int = 180) -> None:
    for fila in range(fila_ini, fila_fin + 1):
        max_lineas = 1
        for col in range(col_ini, col_fin + 1):
            valor = ws.cell(fila, col).value
            if valor is None:
                continue
            texto = str(valor)
            if texto.startswith("="):
                continue
            ancho = ws.column_dimensions[get_column_letter(col)].width or 14
            chars = max(8, int(ancho * 1.08))
            lineas = 0
            for parte in texto.split("\n"):
                lineas += max(1, math.ceil(len(parte) / chars))
            max_lineas = max(max_lineas, lineas)
        ws.row_dimensions[fila].height = min(max_altura, max(min_altura, 15 * max_lineas + 6))


def agregar_validacion(ws, rango: str, valores: str = ESTADOS) -> None:
    dv = DataValidation(
        type="list",
        formula1=f'"{valores}"',
        allow_blank=False,
        showErrorMessage=True,
        showInputMessage=True,
        errorTitle="Valor no permitido",
        error="Seleccione uno de los valores permitidos.",
        promptTitle="Resultado de certificación",
        prompt="Seleccione Pendiente, Aprobado, Fallido o Bloqueado.",
    )
    ws.add_data_validation(dv)
    dv.add(rango)


# ---------------------------------------------------------------------------
# Construcción de datos derivados
# ---------------------------------------------------------------------------
def cargar_json(nombre: str):
    return json.loads((DATOS / nombre).read_text(encoding="utf-8"))


def bloque_responsable(hid: str) -> tuple[str, str]:
    n = int(hid.split("-")[1])
    if 1 <= n <= 13:
        return AREAS[0], "violetiica"
    if 14 <= n <= 25:
        return AREAS[1], "Sgontardo"
    if 26 <= n <= 39:
        return AREAS[2], "jmoropeza33"
    if 40 <= n <= 44 or 49 <= n <= 50:
        return AREAS[3], "Mdargonis"
    if 45 <= n <= 48 or 51 <= n <= 61:
        return AREAS[4], "Mdargonis"
    if 62 <= n <= 72:
        return AREAS[5], "jesusromeroa"
    if 73 <= n <= 80:
        return AREAS[6], "jesusromeroa"
    raise AssertionError(f"HU fuera de rango: {hid}")


def dependencias_hu(hu: dict) -> str:
    refs = []
    for ref in re.findall(r"HU-\d{2}", hu["cuerpo"]):
        if ref != hu["id"] and ref not in refs:
            refs.append(ref)
    if refs:
        texto = ", ".join(refs[:8])
        if len(refs) > 8:
            texto += ", …"
        return texto
    return "Transversal al entorno demo (sin precondición de otra HU)"


def datos_entorno(a123: dict, a45: list, a67: dict) -> list[tuple[str, str, str, str, str]]:
    programa = a123["programa"]
    ciclo = a123["cicloEnCurso"]
    consolidado = a123["cicloConsolidado"]
    evaluacion = a123["evaluacion"]
    cuotas_txt = ", ".join(f"{c['Cuota']}:{c['Estado']}" for c in a45)
    notif = a67["comunicaciones"]["notificaciones"]
    no_leidas = sum(1 for n in notif if not n["leida"])
    politica = a67["comunicaciones"]["politica"]
    consulta = a67["comunicaciones"]["consulta"]
    rep = a67["reporteria"]
    cal = a67["calendario"]
    return [
        (
            AREAS[0],
            f"{programa['nombre']} · ciclo {ciclo['periodoActualCodigo']} cupo {ciclo['cupo']} · {len(ciclo['postulaciones'])} postulaciones · documentos {', '.join(d['tipo'] for d in ciclo['documentos'])}",
            "123d…0200 ciclo 2026-2; 123d…0201 ciclo 2025-2; postulaciones 300–305",
            "Postulante Demo V-26111222; POS-2026-000001..000005; una preparación 300 y una NoElegible 304",
            "datos/areas1-2-3-demo.json",
        ),
        (
            AREAS[1],
            f"Rúbrica {len(evaluacion['rubrica'])} criterios (pesos {', '.join(str(c['peso']) for c in evaluacion['rubrica'])}); umbral discrepancia {evaluacion['umbralDiscrepancia']}; mínimo aprobación {evaluacion['puntajeMinimoAprobacion']}",
            "Evaluaciones semilla: 303 → 9.0 y 5.0; 305 → 8.0 y Asignada; comité evaluador1 interno/evaluador2 externo",
            "Discrepancia 303: 40 puntos > umbral 20; evaluación pendiente de evaluador2 en 305",
            "datos/areas1-2-3-demo.json",
        ),
        (
            AREAS[2],
            f"{programa['nombre']} · {programa['cobertura']['tipo']} {programa['cobertura']['porcentaje']}% · cupo {programa['cupo']} · {programa['duracionEnPeriodos']} periodos · permiteAcumulacion={programa['permiteAcumulacion']} · exigeCompromiso={programa['exigeCompromiso']}",
            f"Programa {PROGRAMA_DEMO}; donante {a123['donante']['nombre']} ({a123['donante']['identificacion']}); aporte {a123['aporte']['monto']}; universidad {a123['universidad']['nombre']}; carrera {a123['universidad']['carreras'][0]['nombre']} costo {a123['universidad']['carreras'][0]['costo']}; oferta 960",
            "Presupuesto derivado 50,000; fecha de convenio -30/+365 días; plazos 10/15/30/10/5 días",
            "datos/areas1-2-3-demo.json",
        ),
        (
            AREAS[3],
            f"7 cuotas ({cuotas_txt}); cuenta Banco Demo Corriente •••• 4501; dos becas semilla del mismo titular",
            "45de0000-0000-4000-8000-000000000100 Activa (6 cuotas); 45de…0200 Suspendida (cuota 7 Detenida); referencias DEMO-1/2/4/DEV-DEMO",
            "Total 1,000 USD programado histórico; 2 Pagados de 100, 1 Fallido, 1 Devuelto, 2 Programados",
            "datos/areas4-5-demo.json + herramientas Ascenso.Demo.Areas45",
        ),
        (
            AREAS[4],
            "Beca activa 45de…0100 y beca suspendida 45de…0200; revisión vencida ayer; constancia certificada DEMO-HU47-4501 (17/20, Inscrito, periodo 2026-2)",
            "Suspensión 45de…0006 motivo Revisión académica / acción Presentar constancia de matrícula; hitos BecaOtorgada, BecaActivada, BecaSuspendida",
            "Calendarios 2026-2 Actual y 2027-1 Futuro; oferta semilla 123d…0530 y beca 123d…0533 para Áreas 1-3",
            "datos/areas4-5-demo.json + README",
        ),
        (
            AREAS[5],
            f"4 notificaciones ({no_leidas} sin leer); consulta abierta '{consulta['asunto']}'; política antelaciones {politica['antelacionesDias']} días / comité {politica['antelacionesDelComiteHoras']} h / sin respuesta {politica['diasSinRespuesta']} días",
            f"Reportería: donante {rep['donante']['nombre']} ({rep['donante']['donanteId']}); aporte {rep['aporte']['monto']}; presupuesto total {rep['presupuesto']['total']} / comprometido {rep['presupuesto']['comprometido']} / desembolsado {rep['presupuesto']['desembolsado']} / disponible {rep['presupuesto']['disponible']}; {len(rep['becas'])} becas; consentimiento beca 45de…0100",
            f"IDs notificación 67de…0010–0013; consulta 67de…0030; bitácora {len(rep['bitacora'])} registros (DesembolsoPagado, ConsentimientoOtorgado, BecaSuspendida)",
            "datos/areas6-7-demo.json",
        ),
        (
            AREAS[6],
            f"Calendario: {cal['actual']['codigo']} Actual (-75/+75 días) y {cal['futuro']['codigo']} Futuro (+76/+200 días); 5 usuarios de personal + 2 cuentas demo; programa {PROGRAMA_DEMO}",
            "Periodo Actual 67de0000-0000-4000-8000-000000000001; Futuro 67de…0002; usuarios direccion/coordinador/finanzas/evaluador1/evaluador2; cuentas postulante/becario",
            "Coordinador con alcance al programa 8a2c5d10-3b4e-4f61-8c70-00000000c0a1; evaluador2 externo institución Universidad Demo",
            "datos/areas6-7-demo.json + deploy/keycloak/sembrar-area7-demo.ps1",
        ),
    ]


def secuencia_arranque() -> list[tuple[str, str, str, str, str]]:
    return [
        ("Arranque unificado", "./deploy/demo/preparar-entorno-demo.ps1", "Ejecuta Keycloak, semilla Área 7, calendario, Áreas 1-3, 4-5 (si aplica) y 6-7; luego verifica todas las áreas.", "Código 0 y verificadores en verde.", "deploy/demo/preparar-entorno-demo.ps1"),
        ("Vista previa sin ejecutar", "./deploy/demo/preparar-entorno-demo.ps1 -WhatIf", "Muestra los pasos y scripts que se ejecutarían sin conectar ni modificar datos (SupportsShouldProcess).", "Lista de pasos sin cambios en bases.", "parámetro -WhatIf"),
        ("Solo verificación", "./deploy/demo/preparar-entorno-demo.ps1 -SoloVerificar", "Omite todas las siembras y ejecuta únicamente los verificadores de Áreas 1-3, 4-5 y 6-7.", "Resúmenes de verificación correctos; sin mutaciones.", "parámetro -SoloVerificar"),
        ("Omitir Keycloak", "./deploy/demo/preparar-entorno-demo.ps1 -OmitirKeycloak", "No ejecuta aprovisionar-demo.ps1; asume realm, clientes y usuarios ya creados; sí ejecuta la semilla del Área 7.", "Semilla de identidades existente y verificadores en verde.", "parámetro -OmitirKeycloak"),
        ("Omitir Áreas 4 y 5", "./deploy/demo/preparar-entorno-demo.ps1 -OmitirAreas45", "No siembra ni verifica Áreas 4-5; no requiere claves de Desembolsos.", "Resto de áreas sembradas y verificadas.", "parámetro -OmitirAreas45"),
        ("Ruta de claves", "./deploy/demo/preparar-entorno-demo.ps1 -RutaClaves <ruta-local>", "Pasa la ruta local del volumen de claves ya inicializado por Desembolsos a la siembra y verificación de Áreas 4-5.", "Claves compartidas y agregados financieros descifrables.", "parámetro -RutaClaves"),
        ("Ruta de entorno", "./deploy/demo/preparar-entorno-demo.ps1 -RutaDelEnv <ruta-.env>", "Usa un archivo .env distinto al de la raíz para todos los pasos.", "Conexiones y secretos leídos del archivo indicado.", "parámetro -RutaDelEnv"),
        ("Aislado Áreas 1-3", "./deploy/demo/sembrar-areas1-2-3-demo.ps1 -Aislado", "Crea PostgreSQL 16 desechable, migra y carga Áreas 1-3 dos veces con Testcontainers.", "Verificación aislada correcta y contenedor destruido.", "prueba aislada"),
        ("Aislado Áreas 4-5", "./deploy/demo/sembrar-areas4-5-demo.ps1 -Aislado", "Crea PostgreSQL 16 desechable, aplica migraciones y prueba agregados financieros, claves, cuotas, HU-46, HU-47 y HU-61.", "Verificación aislada correcta y entorno destruido.", "prueba aislada"),
        ("Aislado Áreas 6-7", "./deploy/demo/sembrar-areas6-7-demo.ps1 -Aislado", "Crea PostgreSQL 16 desechable, migra y valida calendario, notificaciones, consultas, proyecciones y bitácora íntegra.", "Verificación aislada correcta y entorno destruido.", "prueba aislada"),
    ]


# ---------------------------------------------------------------------------
# Construcción del libro
# ---------------------------------------------------------------------------
def construir_libro(hus: list[dict], a123: dict, a45: list, a67: dict) -> tuple[Workbook, dict]:
    libro = Workbook()
    libro.remove(libro.active)

    # --- Resumen -----------------------------------------------------------
    ws_res = libro.create_sheet("Resumen")
    preparar_hoja(ws_res, freeze="A2")
    ajustar_anchos(ws_res, [38, 14, 14, 14, 14, 14, 14])
    ws_res.append(["Área / Bloque", "Total HU", "Pendiente", "Aprobado", "Fallido", "Bloqueado", "% Avance"])
    pintar_encabezado(ws_res, 1, 1, 7)
    for i, area in enumerate(AREAS, 2):
        ws_res.cell(i, 1, area)
        ws_res.cell(i, 2, f"=COUNTIF(Certificacion_80_HU!$B$2:$B$81,$A{i})")
        ws_res.cell(i, 3, f'=COUNTIFS(Certificacion_80_HU!$B$2:$B$81,$A{i},Certificacion_80_HU!$K$2:$K$81,"Pendiente")')
        ws_res.cell(i, 4, f'=COUNTIFS(Certificacion_80_HU!$B$2:$B$81,$A{i},Certificacion_80_HU!$K$2:$K$81,"Aprobado")')
        ws_res.cell(i, 5, f'=COUNTIFS(Certificacion_80_HU!$B$2:$B$81,$A{i},Certificacion_80_HU!$K$2:$K$81,"Fallido")')
        ws_res.cell(i, 6, f'=COUNTIFS(Certificacion_80_HU!$B$2:$B$81,$A{i},Certificacion_80_HU!$K$2:$K$81,"Bloqueado")')
        ws_res.cell(i, 7, f"=IF(B{i}=0,0,D{i}/B{i})")
    total_row = 9
    ws_res.cell(total_row, 1, "Total")
    ws_res.cell(total_row, 2, "=COUNTA(Certificacion_80_HU!$A$2:$A$81)")
    ws_res.cell(total_row, 3, '=COUNTIF(Certificacion_80_HU!$K$2:$K$81,"Pendiente")')
    ws_res.cell(total_row, 4, '=COUNTIF(Certificacion_80_HU!$K$2:$K$81,"Aprobado")')
    ws_res.cell(total_row, 5, '=COUNTIF(Certificacion_80_HU!$K$2:$K$81,"Fallido")')
    ws_res.cell(total_row, 6, '=COUNTIF(Certificacion_80_HU!$K$2:$K$81,"Bloqueado")')
    ws_res.cell(total_row, 7, f"=IF(B{total_row}=0,0,D{total_row}/B{total_row})")
    pintar_filas(ws_res, 2, total_row, 1, 7, columnas_centradas={2, 3, 4, 5, 6, 7}, columnas_numero={2: "0", 3: "0", 4: "0", 5: "0", 6: "0", 7: "0.0%"})
    for col in range(1, 8):
        c = ws_res.cell(total_row, col)
        c.font = Font(name=FUENTE, bold=True, color=AZUL, size=10)
        c.fill = color_fondo(CLARO)
    ws_res.auto_filter.ref = "A1:G9"
    ws_res.row_dimensions[1].height = 30
    for r in range(2, 10):
        ws_res.row_dimensions[r].height = 24
    # Bloque casos 401/403 y E2E
    pintar_titulo_bloque(ws_res, 11, 1, 7, "Resumen de casos 401/403 y flujos de integración E2E")
    for j, texto in enumerate(["Bloque", "Total", "Pendiente", "Aprobado", "Fallido", "Bloqueado", "% Avance"], 1):
        ws_res.cell(12, j, texto)
    pintar_encabezado(ws_res, 12, 1, 7, altura=26)
    casos_last = 1 + len(CASOS_SEGURIDAD)
    flujos_last = 1 + len(FLUJOS_E2E)
    ws_res.cell(13, 1, "Casos 401/403")
    ws_res.cell(13, 2, f"=COUNTA(Casos_Seguridad_401_403!$A$2:$A${casos_last})")
    for col, estado in [(3, "Pendiente"), (4, "Aprobado"), (5, "Fallido"), (6, "Bloqueado")]:
        ws_res.cell(13, col, f'=COUNTIF(Casos_Seguridad_401_403!$G$2:$G${casos_last},"{estado}")')
    ws_res.cell(13, 7, "=IF(B13=0,0,D13/B13)")
    ws_res.cell(14, 1, "Flujos E2E")
    ws_res.cell(14, 2, f"=COUNTA(Flujos_Integracion_E2E!$A$2:$A${flujos_last})")
    for col, estado in [(3, "Pendiente"), (4, "Aprobado"), (5, "Fallido"), (6, "Bloqueado")]:
        ws_res.cell(14, col, f'=COUNTIF(Flujos_Integracion_E2E!$G$2:$G${flujos_last},"{estado}")')
    ws_res.cell(14, 7, "=IF(B14=0,0,D14/B14)")
    pintar_filas(ws_res, 13, 14, 1, 7, columnas_centradas={2, 3, 4, 5, 6, 7}, columnas_numero={2: "0", 3: "0", 4: "0", 5: "0", 6: "0", 7: "0.0%"})
    for r in (13, 14):
        ws_res.row_dimensions[r].height = 24
    ws_res.cell(16, 1, "Los porcentajes de avance se recalculan al cambiar la columna Resultado en las hojas de certificación. No edite fórmulas.")
    ws_res.merge_cells("A16:G16")
    ws_res.cell(16, 1).font = Font(name=FUENTE, italic=True, color=AZUL, size=9)
    ws_res.cell(16, 1).alignment = Alignment(wrap_text=True, vertical="center")

    # --- Usuarios_y_Entorno ------------------------------------------------
    ws_usr = libro.create_sheet("Usuarios_y_Entorno")
    preparar_hoja(ws_usr, freeze="B2")
    ajustar_anchos(ws_usr, [38, 30, 20, 48, 52])
    ws_usr.append(["Cuenta demo", "Rol", "Exige 2FA", "Alcance / Programa", "Uso en certificación"])
    pintar_encabezado(ws_usr, 1, 1, 5)
    for fila in CUENTAS_DEMO:
        ws_usr.append(list(fila))
    pintar_filas(ws_usr, 2, 8, 1, 5, columnas_centradas={3})
    ajustar_altura_filas(ws_usr, 2, 8, 1, 5, max_altura=80)
    ws_usr.auto_filter.ref = "A1:E8"

    pintar_titulo_bloque(ws_usr, 10, 1, 5, "Datos sembrados clave por área")
    for j, texto in enumerate(["Área", "Datos sembrados clave", "IDs / valores", "Verificación esperada", "Fuente"], 1):
        ws_usr.cell(11, j, texto)
    pintar_encabezado(ws_usr, 11, 1, 5, altura=26)
    fila = 12
    for fila_dato in datos_entorno(a123, a45, a67):
        for col, valor in enumerate(fila_dato, 1):
            ws_usr.cell(fila, col, valor)
        fila += 1
    pintar_filas(ws_usr, 12, 18, 1, 5)
    ajustar_altura_filas(ws_usr, 12, 18, 1, 5, max_altura=120)

    pintar_titulo_bloque(ws_usr, 20, 1, 5, "Secuencia de arranque y flags de preparar-entorno-demo.ps1")
    for j, texto in enumerate(["Paso / Flag", "Comando", "Cuándo usarlo / qué hace", "Resultado esperado", "Referencia"], 1):
        ws_usr.cell(21, j, texto)
    pintar_encabezado(ws_usr, 21, 1, 5, altura=26)
    fila = 22
    for fila_dato in secuencia_arranque():
        for col, valor in enumerate(fila_dato, 1):
            ws_usr.cell(fila, col, valor)
        fila += 1
    pintar_filas(ws_usr, 22, fila - 1, 1, 5)
    ajustar_altura_filas(ws_usr, 22, fila - 1, 1, 5, max_altura=90)

    # --- Certificacion_80_HU ----------------------------------------------
    ws_cert = libro.create_sheet("Certificacion_80_HU")
    preparar_hoja(ws_cert, freeze="B2")
    ajustar_anchos(ws_cert, [8, 30, 16, 14, 14, 34, 58, 68, 68, 34, 14, 44])
    ws_cert.append([
        "ID", "Área / Bloque", "RF", "Prioridad", "Responsable", "Usuario de prueba",
        "Ruta / Endpoint", "Qué hacer", "Qué debe pasar", "Dependencias", "Resultado", "Evidencia / Notas",
    ])
    pintar_encabezado(ws_cert, 1, 1, 12, altura=32)
    faltantes_cert = set(CERTIFICACION) ^ {h["id"] for h in hus}
    if faltantes_cert:
        raise AssertionError(f"Faltan o sobran HU en la definición de certificación: {sorted(faltantes_cert)}")
    fila = 2
    for hu in hus:
        hid = hu["id"]
        area, responsable = bloque_responsable(hid)
        ruta, usuario, accion, esperado, nota = CERTIFICACION[hid]
        ca_ids = []
        for ca in hu["cas"]:
            cid = ca.split()[0]
            if cid not in ca_ids:
                ca_ids.append(cid)
        resumen_ca = ", ".join(ca_ids[:3])
        if len(ca_ids) > 3:
            resumen_ca += ", …"
        que_hacer = f"{hu['titulo']}. {accion}"
        que_pasa = f"{esperado} CAs: {resumen_ca}."
        evidencia = f"Actor doc.: {hu['actor']}. {nota}"
        dependencias = dependencias_hu(hu)
        ws_cert.append([
            hid, area, hu["rf"], hu["prioridad"], responsable, usuario,
            ruta, que_hacer, que_pasa, dependencias, "Pendiente", evidencia,
        ])
        fila += 1
    pintar_filas(ws_cert, 2, 81, 1, 12, columnas_centradas={1, 3, 4, 11})
    ajustar_altura_filas(ws_cert, 2, 81, 1, 12, min_altura=42, max_altura=180)
    ws_cert.auto_filter.ref = "A1:L81"
    agregar_validacion(ws_cert, "K2:K81")

    # --- Casos_Seguridad_401_403 ------------------------------------------
    ws_seg = libro.create_sheet("Casos_Seguridad_401_403")
    preparar_hoja(ws_seg, freeze="B2")
    ajustar_anchos(ws_seg, [9, 28, 54, 38, 50, 36, 14, 50])
    ws_seg.append([
        "ID", "Área", "Microservicio / Ruta", "Actor / Token usado", "Qué hacer",
        "Respuesta esperada (401/403)", "Resultado", "Evidencia / Notas",
    ])
    pintar_encabezado(ws_seg, 1, 1, 8, altura=32)
    fila = 2
    for cid, area, ruta, actor, accion, esperado, nota in CASOS_SEGURIDAD:
        ws_seg.append([cid, area, ruta, actor, accion, esperado, "Pendiente", nota])
        fila += 1
    casos_last = fila - 1
    pintar_filas(ws_seg, 2, casos_last, 1, 8, columnas_centradas={1, 7})
    ajustar_altura_filas(ws_seg, 2, casos_last, 1, 8, min_altura=30, max_altura=120)
    ws_seg.auto_filter.ref = f"A1:H{casos_last}"
    agregar_validacion(ws_seg, f"G2:G{casos_last}")

    # --- Flujos_Integracion_E2E -------------------------------------------
    ws_e2e = libro.create_sheet("Flujos_Integracion_E2E")
    preparar_hoja(ws_e2e, freeze="B2")
    ajustar_anchos(ws_e2e, [9, 34, 38, 48, 86, 68, 14, 44])
    ws_e2e.append([
        "ID", "Flujo E2E", "Áreas / Microservicios", "Datos semilla", "Pasos en vivo",
        "Resultado esperado", "Resultado", "Evidencia / Notas",
    ])
    pintar_encabezado(ws_e2e, 1, 1, 8, altura=32)
    fila = 2
    for eid, flujo, areas, semilla, pasos, esperado, nota in FLUJOS_E2E:
        ws_e2e.append([eid, flujo, areas, semilla, pasos, esperado, "Pendiente", nota])
        fila += 1
    flujos_last = fila - 1
    pintar_filas(ws_e2e, 2, flujos_last, 1, 8, columnas_centradas={1, 7})
    ajustar_altura_filas(ws_e2e, 2, flujos_last, 1, 8, min_altura=60, max_altura=240)
    ws_e2e.auto_filter.ref = f"A1:H{flujos_last}"
    agregar_validacion(ws_e2e, f"G2:G{flujos_last}")

    # --- Controles ---------------------------------------------------------
    ws_ctl = libro.create_sheet("Controles")
    preparar_hoja(ws_ctl, freeze="A2")
    ajustar_anchos(ws_ctl, [42, 18, 16, 18])
    ws_ctl.append(["Control", "Resultado", "Esperado", "Verificación"])
    pintar_encabezado(ws_ctl, 1, 1, 4, altura=30)
    controles = [
        ("HU certificadas (filas A2:A81)", "=COUNTA(Certificacion_80_HU!A2:A81)", 80, "=B2=C2"),
        ("IDs HU únicos", '=SUMPRODUCT((Certificacion_80_HU!A2:A81<>"")/COUNTIF(Certificacion_80_HU!A2:A81,Certificacion_80_HU!A2:A81&""))', 80, "=B3=C3"),
        ("Casos 401/403 (mínimo 15)", f"=COUNTA(Casos_Seguridad_401_403!A2:A{casos_last})", 15, "=B4>=C4"),
        ("Usuarios demo", "=COUNTA(Usuarios_y_Entorno!A2:A8)", 7, "=B5=C5"),
        ("Flujos E2E (mínimo 6)", f"=COUNTA(Flujos_Integracion_E2E!A2:A{flujos_last})", 6, "=B6>=C6"),
        ("Casos con respuesta 401", f'=COUNTIF(Casos_Seguridad_401_403!F2:F{casos_last},"401*")', 1, "=B7>=C7"),
        ("Casos con respuesta 403", f'=COUNTIF(Casos_Seguridad_401_403!F2:F{casos_last},"403*")', 1, "=B8>=C8"),
        ("Casos transversales M2M", f'=COUNTIF(Casos_Seguridad_401_403!B2:B{casos_last},"Transversal M2M")', 1, "=B9>=C9"),
    ]
    for r, (control, formula, esperado, verificacion) in enumerate(controles, 2):
        ws_ctl.cell(r, 1, control)
        ws_ctl.cell(r, 2, formula)
        ws_ctl.cell(r, 3, esperado)
        ws_ctl.cell(r, 4, verificacion)
    ult_ctl = 1 + len(controles)
    pintar_filas(ws_ctl, 2, ult_ctl, 1, 4, columnas_centradas={2, 3, 4}, columnas_numero={2: "0", 3: "0"})
    for r in range(2, ult_ctl + 1):
        ws_ctl.row_dimensions[r].height = 26
    ws_ctl.auto_filter.ref = f"A1:D{ult_ctl}"

    return libro, {"casos_last": casos_last, "flujos_last": flujos_last}


# ---------------------------------------------------------------------------
# Validaciones posteriores a la escritura
# ---------------------------------------------------------------------------
def validar_libro(hus: list[dict], libro: Workbook, ultimos: dict) -> None:
    control = load_workbook(SALIDA, data_only=False)
    esperadas = [
        "Resumen", "Usuarios_y_Entorno", "Certificacion_80_HU",
        "Casos_Seguridad_401_403", "Flujos_Integracion_E2E", "Controles",
    ]
    assert len(control.sheetnames) == 6, f"Se esperaban 6 hojas y hay {len(control.sheetnames)}"
    assert control.sheetnames == esperadas, f"Hojas inesperadas: {control.sheetnames}"

    # Certificación: exactamente 80 filas, IDs HU-01..HU-80 sin duplicados ni huecos.
    cert = control["Certificacion_80_HU"]
    assert cert.max_row == 81, f"Certificacion_80_HU debe tener 81 filas (encabezado + 80 HU); tiene {cert.max_row}"
    ids = [cert.cell(r, 1).value for r in range(2, 82)]
    ids_esperados = [f"HU-{i:02d}" for i in range(1, 81)]
    assert ids == ids_esperados, "IDs de HU incompletos, duplicados o fuera de orden"
    assert len(set(ids)) == 80, "Hay IDs de HU duplicados"
    for r in range(2, 82):
        for c in range(1, 13):
            valor = cert.cell(r, c).value
            assert valor is not None and str(valor).strip() != "", (
                f"Celda obligatoria vacía en Certificacion_80_HU!{get_column_letter(c)}{r}"
            )
    # Título y actor parseados presentes en la fila correspondiente.
    for r, hu in enumerate(hus, 2):
        assert hu["titulo"] in str(cert.cell(r, 8).value), f"Título de {hu['id']} no incorporado"
        assert hu["actor"] in str(cert.cell(r, 12).value), f"Actor de {hu['id']} no incorporado"
        assert cert.cell(r, 3).value == hu["rf"], f"RF de {hu['id']} no coincide con el documento"
        assert cert.cell(r, 4).value == hu["prioridad"], f"Prioridad de {hu['id']} no coincide"
        assert cert.cell(r, 11).value == "Pendiente", f"Resultado inicial de {hu['id']} no es Pendiente"
    # Validación desplegable en Resultado.
    val_cert = [dv for dv in cert.data_validations.dataValidation if dv.type == "list"]
    assert any(dv.formula1 == f'"{ESTADOS}"' and "K2:K81" in str(dv.sqref) for dv in val_cert), "Falta DataValidation en Certificacion_80_HU!K2:K81"

    # Casos 401/403.
    casos = control["Casos_Seguridad_401_403"]
    casos_last = ultimos["casos_last"]
    assert casos_last - 1 >= 15, f"Se esperaban al menos 15 casos 401/403 y hay {casos_last - 1}"
    assert casos.max_row == casos_last, "Filas de casos inconsistente"
    for r in range(2, casos_last + 1):
        for c in range(1, 9):
            valor = casos.cell(r, c).value
            assert valor is not None and str(valor).strip() != "", (
                f"Celda vacía en Casos_Seguridad_401_403!{get_column_letter(c)}{r}"
            )
    areas_casos = {casos.cell(r, 2).value for r in range(2, casos_last + 1)}
    areas_requeridas = [a for a in AREAS if a != "Área 6 · Comunicaciones y Reportería"]
    areas_requeridas += ["Área 6 · Comunicaciones", "Área 6 · Reportería", "Transversal M2M"]
    for area in areas_requeridas:
        assert area in areas_casos, f"Sin cobertura de casos para {area}"
    responses = [str(casos.cell(r, 6).value) for r in range(2, casos_last + 1)]
    assert any(x.startswith("401") for x in responses), "No hay casos 401"
    assert any(x.startswith("403") for x in responses), "No hay casos 403"
    val_casos = [dv for dv in casos.data_validations.dataValidation if dv.type == "list"]
    assert any(dv.formula1 == f'"{ESTADOS}"' and f"G2:G{casos_last}" in str(dv.sqref) for dv in val_casos), "Falta DataValidation en Casos_Seguridad_401_403"

    # Flujos E2E.
    e2e = control["Flujos_Integracion_E2E"]
    flujos_last = ultimos["flujos_last"]
    assert flujos_last - 1 >= 6, "Se esperaban al menos 6 flujos E2E"
    for r in range(2, flujos_last + 1):
        for c in range(1, 9):
            valor = e2e.cell(r, c).value
            assert valor is not None and str(valor).strip() != "", (
                f"Celda vacía en Flujos_Integracion_E2E!{get_column_letter(c)}{r}"
            )
    val_e2e = [dv for dv in e2e.data_validations.dataValidation if dv.type == "list"]
    assert any(dv.formula1 == f'"{ESTADOS}"' and f"G2:G{flujos_last}" in str(dv.sqref) for dv in val_e2e), "Falta DataValidation en Flujos_Integracion_E2E"

    # Usuarios demo = 7 cuentas exactas.
    usr = control["Usuarios_y_Entorno"]
    cuentas = [usr.cell(r, 1).value for r in range(2, 9)]
    assert len(cuentas) == 7 and all(cuentas), "Usuarios_y_Entorno debe tener 7 cuentas demo en A2:A8"
    esperadas_cuentas = [
        "direccion.demo@ascenso.test", "coordinador.demo@ascenso.test", "finanzas.demo@ascenso.test",
        "evaluador1.demo@ascenso.test", "evaluador2.demo@ascenso.test",
        "postulante.demo@ascenso.test", "becario.demo@ascenso.test",
    ]
    assert set(cuentas) == set(esperadas_cuentas), f"Cuentas demo inesperadas: {cuentas}"
    for r in range(2, 9):
        for c in range(1, 6):
            assert str(usr.cell(r, c).value or "").strip() != "", f"Celda vacía en Usuarios_y_Entorno!{get_column_letter(c)}{r}"

    # Resumen: fórmulas reales.
    res = control["Resumen"]
    for r in range(2, 9):
        assert str(res.cell(r, 2).value).startswith("=COUNTIF("), f"Falta COUNTIF en Resumen!B{r}"
        for c in (3, 4, 5, 6):
            assert "COUNTIFS(" in str(res.cell(r, c).value), f"Falta COUNTIFS en Resumen!{get_column_letter(c)}{r}"
    assert "COUNTA(" in str(res.cell(9, 2).value), "Falta COUNTA en total de Resumen"
    assert "COUNTIF(" in str(res.cell(9, 3).value), "Falta COUNTIF en total de Resumen"
    assert "COUNTA(" in str(res.cell(13, 2).value), "Falta COUNTA en resumen de casos"
    assert "COUNTA(" in str(res.cell(14, 2).value), "Falta COUNTA en resumen de flujos"

    # Controles: fórmulas exactas solicitadas.
    ctl = control["Controles"]
    assert ctl["B2"].value == "=COUNTA(Certificacion_80_HU!A2:A81)", "Fórmula B2 de Controles incorrecta"
    assert ctl["C2"].value == 80, "Esperado de B2 debe ser 80"
    assert ctl["D2"].value == "=B2=C2", "Verificación D2 incorrecta"
    assert "COUNTA(Casos_Seguridad_401_403!" in str(ctl["B4"].value), "Fórmula de conteo de casos incorrecta"
    assert ctl["D4"].value == "=B4>=C4", "Verificación de casos >=15 incorrecta"
    assert ctl["B5"].value == "=COUNTA(Usuarios_y_Entorno!A2:A8)", "Fórmula de usuarios demo incorrecta"
    assert ctl["C5"].value == 7 and ctl["D5"].value == "=B5=C5", "Control de usuarios demo incorrecto"
    assert "COUNTA(Flujos_Integracion_E2E!" in str(ctl["B6"].value), "Fórmula de flujos E2E incorrecta"
    assert ctl["D6"].value == "=B6>=C6", "Verificación de flujos >=6 incorrecta"

    # Cero ocurrencias del rol no oficial en todo el libro (se verifica también que no aparezca
    # como subcadena sensible a mayúsculas en ninguna celda).
    patron = re.compile(r"(?<!\w)Auditor(?!\w)")
    for ws in control.worksheets:
        for row in ws.iter_rows():
            for cell in row:
                if isinstance(cell.value, str) and ("Auditor" in cell.value or patron.search(cell.value)):
                    raise AssertionError(f"Rol no permitido en {ws.title}!{cell.coordinate}: {cell.value!r}")

    # Verificar que las rutas de los casos existen en la matriz real.
    matriz_texto = MATRIZ_MD.read_text(encoding="utf-8")
    rutas_matriz = extraer_rutas_matriz(matriz_texto)
    for _, _, micro_ruta, *_ in CASOS_SEGURIDAD:
        ruta = micro_ruta.split(" · ", 1)[1]
        ruta = re.sub(r"^(?:GET|POST|PUT|DELETE|PATCH)\s+", "", ruta).strip()
        normalizada = normalizar_ruta(ruta)
        # La ruta de /api/conflictos-de-interes y /api/seguimiento/becas/{becaId} están en la matriz como GET.
        assert normalizada in rutas_matriz, f"Ruta de caso no encontrada en matriz-roles.md: {ruta}"


def main() -> int:
    if not HU_MD.exists():
        raise FileNotFoundError(f"No existe el documento de historias: {HU_MD}")
    if not MATRIZ_MD.exists():
        raise FileNotFoundError(f"No existe la matriz de roles: {MATRIZ_MD}")

    texto_hus = HU_MD.read_text(encoding="utf-8")
    hus = parsear_hus(texto_hus)
    assert len(hus) == 80, f"Se esperaban 80 HU en el documento y se encontraron {len(hus)}"
    assert [h["id"] for h in hus] == [f"HU-{i:02d}" for i in range(1, 81)], "El documento no contiene HU-01..HU-80 en orden"
    for h in hus:
        assert h["titulo"], f"Sin título: {h['id']}"
        assert h["rf"], f"Sin RF: {h['id']}"
        assert h["prioridad"], f"Sin prioridad: {h['id']}"
        assert h["actor"], f"Sin actor principal: {h['id']}"
        assert h["flujo"], f"Sin flujo principal: {h['id']}"
        assert len(h["cas"]) >= 1, f"Sin criterios de aceptación: {h['id']}"

    matriz_texto = MATRIZ_MD.read_text(encoding="utf-8")
    assert "## 5. Escenarios base `401` / `403` por área" in matriz_texto, "No se encontró la sección 5 de matriz-roles.md"
    a123 = cargar_json("areas1-2-3-demo.json")
    a45 = cargar_json("areas4-5-demo.json")
    a67 = cargar_json("areas6-7-demo.json")

    libro, ultimos = construir_libro(hus, a123, a45, a67)
    libro.calculation.fullCalcOnLoad = True
    libro.save(SALIDA)
    validar_libro(hus, libro, ultimos)
    print(f"Libro generado y validado: {SALIDA}")
    print(f"  Hojas: 6 · HU: 80 · Casos 401/403: {ultimos['casos_last'] - 1} · Flujos E2E: {ultimos['flujos_last'] - 1}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
